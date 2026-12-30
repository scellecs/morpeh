#if UNITY_EDITOR
#define MORPEH_DEBUG
#define MORPEH_PROFILING
#endif
#if !MORPEH_DEBUG
#define MORPEH_DEBUG_DISABLED
#endif

#if ENABLE_MONO || ENABLE_IL2CPP
#define MORPEH_UNITY
#endif

namespace Scellecs.Morpeh {
    using System;
    using System.Collections.Generic;
    using System.Runtime.CompilerServices;
    using Collections;
    using JetBrains.Annotations;
    using Unity.IL2CPP.CompilerServices;
    using UnityEngine;

    [Il2CppSetOption(Option.NullChecks, false)]
    [Il2CppSetOption(Option.ArrayBoundsChecks, false)]
    [Il2CppSetOption(Option.DivideByZeroChecks, false)]
    public static class WorldExtensions {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static World Initialize(this World world) {
            var id = -1;
            for (int i = 0; i < WorldConstants.MAX_WORLDS_COUNT; i++) {
                if (World.worldsIndices[i] == 0) {
                    id = i;
                    break;
                }
            }

            world.identifier        = id;
            world.generation        = World.worldsGens[id];
            world.worldTag          = (uint)(((id & 0xFF) << 8) | (world.generation & 0xFF));
            world.freeEntityIDs     = new IntStack();
            world.stashes           = new IStash[WorldConstants.DEFAULT_STASHES_CAPACITY];

            world.entitiesCount    = 0;
            world.entitiesLength   = 0;
            world.entitiesCapacity = WorldConstants.DEFAULT_ENTITIES_CAPACITY;
            world.entityIdLimit    = (uint)(world.entitiesCapacity - 1);
            
            world.entities = new EntityData[world.entitiesCapacity];
            world.entitiesGens = new ushort[world.entitiesCapacity];
            world.dirtyEntities    = new IntSparseSet(world.entitiesCapacity);
            world.disposedEntities = new IntSparseSet(world.entitiesCapacity);
            world.dirtyBuffer      = new DirtyComponentBuffer(32);

            world.archetypes      = new ArchetypeStore();
            world.archetypesCount = 0;
            
            world.archetypePool        = new ArchetypePool(32);
            world.emptyArchetypes      = new Archetype[32];
            world.emptyArchetypesCount = 0;

            world.retiredData      = new UnmanagedByteArray[4];
            world.retiredDataCount = 0;

            world.componentsFiltersWith = new ComponentsToFiltersRelation(128);
            world.componentsFiltersWithout = new ComponentsToFiltersRelation(128);

            world.ApplyAddWorld();
            return world;
        }

        internal static void ApplyAddWorld(this World world) {
            World.worlds[World.worldsCount] = world;
            World.worldsIndices[world.identifier] = World.worldsCount + 1;
            World.defaultWorld = World.worlds[0];
            World.worldsCount++;
        }

        internal static void ApplyRemoveWorld(this World world) {
            unchecked {
                World.worldsGens[world.identifier]++;
            }

            var currentIndex = World.worldsIndices[world.identifier] - 1;
            World.worldsCount--;

            if (currentIndex < World.worldsCount) {
                var swapWorld = World.worlds[World.worldsCount];
                World.worlds[currentIndex] = swapWorld;
                World.worldsIndices[swapWorld.identifier] = currentIndex + 1;
            }

            World.worlds[World.worldsCount] = null;
            World.worldsIndices[world.identifier] = 0;
            World.defaultWorld = World.worldsCount > 0 ? World.worlds[0] : null;
            world.identifier = -1;
            world.generation = -1;
        }

#if MORPEH_UNITY && !MORPEH_DISABLE_AUTOINITIALIZATION
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
#endif
        [PublicAPI]
        public static void InitializationDefaultWorld() {
            World.DisposeAllWorlds();

            var defaultWorld = World.Create();
#if MORPEH_UNITY
            var go = new GameObject {
                name      = "MORPEH_UNITY_RUNTIME_HELPER",
                hideFlags = HideFlags.DontSaveInEditor
            };
            go.AddComponent<UnityRuntimeHelper>();
            go.hideFlags = HideFlags.HideAndDontSave;
            UnityEngine.Object.DontDestroyOnLoad(go);
#endif
        }

        [PublicAPI]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void JobsComplete(this World world) {
            world.ThreadSafetyCheck();
#if MORPEH_BURST
            world.JobHandle.Complete();
#endif
        }

        [PublicAPI]
        public static void Commit(this World world) {
            MLogger.LogTrace("[WorldExtensions] Commit");
            
            world.ThreadSafetyCheck();
            
#if MORPEH_DEBUG
            if (world.iteratorLevel > 0) {
                MLogger.LogError("You can not call world.Commit() inside Filter foreach loop. Place it outside of foreach block. ");
                return;
            }
            
            world.newMetrics.commits++;
#endif
            
            MLogger.BeginSample("World.Commit()");
#if MORPEH_DEBUG && MORPEH_BURST
            if (world.dirtyEntities.count > 0 && (world.JobHandle.IsCompleted == false)) {
                MLogger.LogError("You have changed entities before all scheduled jobs are completed. This may lead to unexpected behavior or crash. Jobs will be forced.");
                world.JobsComplete();
            }
#endif
            if (world.disposedEntities.count > 0) {
                world.CompleteDisposals();
            }
            
            if (world.dirtyEntities.count > 0) {
#if MORPEH_DEBUG
                world.newMetrics.migrations += world.dirtyEntities.count;
#endif
                world.ApplyTransientChanges();
            }

            if (world.emptyArchetypesCount > 0) {
                world.ClearEmptyArchetypes();
            }

            MLogger.EndSample();
            
            MLogger.LogTrace("[WorldExtensions] Commit done");
        }
        
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void CompleteDisposals(this World world) {
            var sparseSet = world.disposedEntities;
            var dense = sparseSet.dense;
            var entities = world.entities;

            for (var i = sparseSet.count - 1; i >= 0; i--) {
                var entityId = dense[i];
                world.CompleteEntityDisposal(entityId, ref entities[entityId]);
            }

            sparseSet.count = 0;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void ApplyTransientChanges(this World world) {
            var sparseSet = world.dirtyEntities;
            var dense = sparseSet.dense;
            var entities = world.entities;
            var dirtyBuffer = world.dirtyBuffer;
            var addedCounts = dirtyBuffer.addedCounts;
            var removedCounts = dirtyBuffer.removedCounts;

            ArchetypeHash lastNextHash = default;
            Archetype lastNextArchetype = null;

            for (var i = sparseSet.count - 1; i >= 0; i--) {
                var entityId = dense[i];
                ref var entityData = ref entities[entityId];

                var slot = entityData.dirtySlot - 1;
                var addedCount = addedCounts[slot];
                var removedCount = removedCounts[slot];
                var currentArchetype = entityData.currentArchetype;
                var currentComponentsCount = currentArchetype != null ? currentArchetype.components.length : 0;
                var nextComponentsCount = currentComponentsCount + addedCount - removedCount;

                if (nextComponentsCount == 0) {
                    world.CompleteEntityDisposal(entityId, ref entityData);
                    world.IncrementGeneration(entityId);
                    --world.entitiesCount;
                } else if (addedCount + removedCount > 0) {
                    world.ApplyTransientChanges(entityId, ref entityData, slot, addedCount, removedCount, ref lastNextHash, ref lastNextArchetype);
                } else {
                    entityData.dirtySlot = 0;
                }
            }

            sparseSet.count = 0;
            dirtyBuffer.Reset();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void RetireData(this World world, UnmanagedByteArray data) {
            if (world.retiredDataCount == world.retiredData.Length) {
                Array.Resize(ref world.retiredData, world.retiredDataCount << 1);
            }

            world.retiredData[world.retiredDataCount++] = data;
        }

        [PublicAPI]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void FreeRetiredData(this World world) {
            if (world.retiredDataCount > 0) {
                world.FreeRetiredDataInternal();
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void FreeRetiredDataInternal(this World world) {
            var retiredData = world.retiredData;
            for (var i = 0; i < world.retiredDataCount; i++) {
                retiredData[i].Dispose();
                retiredData[i] = default;
            }

            world.retiredDataCount = 0;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void ClearEmptyArchetypes(this World world) {
            var emptyArchetypes = world.emptyArchetypes;
            
            for (var i = world.emptyArchetypesCount - 1; i >= 0; i--) {
                var archetype = emptyArchetypes[i];
                
                if (!archetype.IsEmpty()) {
                    MLogger.LogTrace($"[WorldExtensions] Archetype {archetype.hash} is not empty after complete migration of entities");
                    continue;
                }
                
                MLogger.LogTrace($"[WorldExtensions] Remove archetype {archetype.hash}");
                
                for (int slotIndex = 0, lastIndex = archetype.filtersMap.lastIndex; slotIndex < lastIndex; slotIndex++) {
                    if (archetype.filtersMap.slots[slotIndex] - 1 < 0) {
                        continue;
                    }
                    
                    archetype.filters[slotIndex].RemoveArchetypeAt(archetype.filterSlots[slotIndex]);
                }
                
                archetype.ClearFilters();
                archetype.components.Clear();
                archetype.componentIdsLength = 0;
                
                world.archetypes.Remove(archetype);
                world.archetypesCount--;
                world.archetypePool.Return(archetype);

                emptyArchetypes[i] = null;
            }
            
            world.emptyArchetypesCount = 0;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static void TransientChangeAddComponent(this World world, int entityId, ref TypeInfo typeInfo) {
            ref var entityData = ref world.entities[entityId];
            entityData.nextArchetypeHash = entityData.nextArchetypeHash.Combine(typeInfo.hash);

            var dirtyBuffer = world.dirtyBuffer;
            var dirtySlot = entityData.dirtySlot;
            int slot;
            if (dirtySlot == 0) {
                slot = dirtyBuffer.AllocateSlot();
                entityData.dirtySlot = slot + 1;
                world.dirtyEntities.AddUnchecked(entityId);
            } else {
                slot = dirtySlot - 1;
                if (dirtyBuffer.TryCancelRemoved(slot, typeInfo.id)) {
                    return;
                }
            }

            dirtyBuffer.AddComponent(slot, typeInfo.id);

            MLogger.LogTrace($"[AddComponent] To: {entityData.nextArchetypeHash}");
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static void TransientChangeRemoveComponent(this World world, int entityId, ref TypeInfo typeInfo) {
            ref var entityData = ref world.entities[entityId];
            entityData.nextArchetypeHash = entityData.nextArchetypeHash.Combine(typeInfo.hash);

            var dirtyBuffer = world.dirtyBuffer;
            var dirtySlot = entityData.dirtySlot;
            int slot;
            if (dirtySlot == 0) {
                slot = dirtyBuffer.AllocateSlot();
                entityData.dirtySlot = slot + 1;
                world.dirtyEntities.AddUnchecked(entityId);
            } else {
                slot = dirtySlot - 1;
                if (dirtyBuffer.TryCancelAdded(slot, typeInfo.id)) {
                    return;
                }
            }

            dirtyBuffer.RemoveComponent(slot, typeInfo.id);

            MLogger.LogTrace($"[RemoveComponent] To: {entityData.nextArchetypeHash}");
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static unsafe void ApplyTransientChanges(this World world, int entityId, ref EntityData entityData, int dirtySlot, int addedCount, int removedCount, ref ArchetypeHash lastNextHash, ref Archetype lastNextArchetype) {
            Archetype nextArchetype;
            var nextHash = entityData.nextArchetypeHash;
            if (lastNextArchetype != null && nextHash == lastNextHash) {
                nextArchetype = lastNextArchetype;
            } else {
                if (!world.archetypes.TryGet(nextHash, out nextArchetype)) {
                    nextArchetype = world.CreateMigratedArchetype(ref entityData, dirtySlot, addedCount, removedCount);
                }
                lastNextHash = nextHash;
                lastNextArchetype = nextArchetype;
            }

            var indexInNextArchetype = nextArchetype.AddEntity(world.GetEntityAtIndex(entityId));

            var currentArchetype = entityData.currentArchetype;
            if (currentArchetype != null) {
                var index = entityData.indexInCurrentArchetype;
                var lastIndex = --currentArchetype.length;
                if (index < lastIndex) {
                    var moved = currentArchetype.entities.ptr[lastIndex];
                    currentArchetype.entities.ptr[index] = moved;
                    world.entities[moved.Id].indexInCurrentArchetype = index;
                } else if (lastIndex == 0) {
                    world.TryScheduleArchetypeForRemoval(currentArchetype);
                }
            }

            entityData.currentArchetype = nextArchetype;
            entityData.indexInCurrentArchetype = indexInNextArchetype;
            entityData.dirtySlot = 0;
            entityData.nextArchetypeHash = nextArchetype.hash;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static void TryScheduleArchetypeForRemoval(this World world, Archetype archetype) {
            if (!archetype.IsEmpty()) {
                return;
            }
            
            MLogger.LogTrace($"[WorldExtensions] Schedule archetype {archetype.hash} for removal");
            if (world.emptyArchetypesCount == world.emptyArchetypes.Length) {
                world.GrowEmptyArchetypes();
            }
            
            world.emptyArchetypes[world.emptyArchetypesCount++] = archetype;
        }
        
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void GrowEmptyArchetypes(this World world) {
            ArrayHelpers.Grow(ref world.emptyArchetypes, world.emptyArchetypesCount << 1);
        }
        
        internal static Archetype CreateMigratedArchetype(this World world, ref EntityData entityData, int dirtySlot, int addedCount, int removedCount) {
            var nextArchetype = world.archetypePool.Rent(entityData.nextArchetypeHash);
            var dirtyBuffer = world.dirtyBuffer;
            int addedOffset = 0;
            int removedOffset = 0;
            int[] addedArr = addedCount > 0 ? dirtyBuffer.GetAddedBuffer(dirtySlot, addedCount, out addedOffset) : null;
            int[] removedArr = removedCount > 0 ? dirtyBuffer.GetRemovedBuffer(dirtySlot, removedCount, out removedOffset) : null;

            if (entityData.currentArchetype != null) {
                var filtersMap = entityData.currentArchetype.filtersMap;
                var filters = entityData.currentArchetype.filters;

                for (int slotIndex = 0, lastIndex = filtersMap.lastIndex; slotIndex < lastIndex; slotIndex++) {
                    if (filtersMap.slots[slotIndex] - 1 < 0) {
                        continue;
                    }

                    var filter = filters[slotIndex];

                    var match = true;

                    for (var i = addedCount - 1; i >= 0; i--) {
                        if (filter.IsExcluded(addedArr[addedOffset + i])) {
                            match = false;
                            break;
                        }
                    }

                    if (match) {
                        for (var i = removedCount - 1; i >= 0; i--) {
                            if (filter.IsIncluded(removedArr[removedOffset + i])) {
                                match = false;
                                break;
                            }
                        }
                    }

                    if (!match) {
                        continue;
                    }

                    filter.AddArchetype(nextArchetype);
                }

                entityData.currentArchetype.components.CopyTo(nextArchetype.components);
            }

            for (var i = addedCount - 1; i >= 0; i--) {
                nextArchetype.components.Add(addedArr[addedOffset + i]);
            }

            for (var i = removedCount - 1; i >= 0; i--) {
                nextArchetype.components.Remove(removedArr[removedOffset + i]);
            }

            nextArchetype.SyncComponentIds();

            for (var i = addedCount - 1; i >= 0; i--) {
                var filters = world.componentsFiltersWith.GetFilters(addedArr[addedOffset + i]);
                if (filters == null) {
                    continue;
                }

                ScanFilters(nextArchetype, filters);
            }

            for (var i = removedCount - 1; i >= 0; i--) {
                var filters = world.componentsFiltersWithout.GetFilters(removedArr[removedOffset + i]);
                if (filters == null) {
                    continue;
                }

                ScanFilters(nextArchetype, filters);
            }

            world.archetypes.Add(nextArchetype);
            world.archetypesCount++;

            return nextArchetype;
        }

        internal static void ScanFilters(Archetype archetype, Filter[] filters) {
            for (var i = filters.Length - 1; i >= 0; i--) {
                var filter = filters[i];
                
                if (filter.includedTypeIds.Length > archetype.components.length) {
                    continue;
                }
                    
                filter.AddArchetypeIfMatches(archetype);
            }
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static unsafe void CompleteEntityDisposal(this World world, int entityId, ref EntityData entityData) {
            var currentArchetype = entityData.currentArchetype;
            if (currentArchetype != null) {
                var index = entityData.indexInCurrentArchetype;
                var lastIndex = --currentArchetype.length;
                if (index < lastIndex) {
                    var moved = currentArchetype.entities.ptr[lastIndex];
                    currentArchetype.entities.ptr[index] = moved;
                    world.entities[moved.Id].indexInCurrentArchetype = index;
                } else if (lastIndex == 0) {
                    world.TryScheduleArchetypeForRemoval(currentArchetype);
                }
            }

            entityData.currentArchetype = null;
            entityData.indexInCurrentArchetype = -1;
            entityData.dirtySlot = 0;
            entityData.nextArchetypeHash = default;

            world.freeEntityIDs.Push(entityId);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static void IncrementGeneration(this World world, int entityId) {
            unchecked {
                world.entitiesGens[entityId]++;
            }
        }

        [PublicAPI]
        public static void WarmupArchetypes(this World world, int count) {
            world.ThreadSafetyCheck();
            
            world.archetypePool.WarmUp(count);
        }

        [PublicAPI]
        public static void SetThreadId(this World world, int threadId) {
            world.ThreadSafetyCheck();
            world.threadIdLock = threadId;
        }
        
        [PublicAPI]
        public static int GetThreadId(this World world) {
            return world.threadIdLock;
        }

        [System.Diagnostics.Conditional("MORPEH_THREAD_SAFETY")]
        internal static void ThreadSafetyCheck(this World world) {
            if (world == null) {
                return;
            }

            var currentThread = Environment.CurrentManagedThreadId;
            if (world.threadIdLock != currentThread) {
                ThreadSafetyCheckFailedException.Throw(currentThread, world.threadIdLock);
            }
        }
        
        [PublicAPI]
#if !MORPEH_SUPPRESS_OBSOLETE
        [Obsolete("Will be removed in future versions")]
#endif
        public static AspectFactory<T> GetAspectFactory<T>(this World world) where T : struct, IAspect {
            world.ThreadSafetyCheck();
            var aspectFactory = default(AspectFactory<T>);
            aspectFactory.value.OnGetAspectFactory(world);
            return aspectFactory;
        }
        
        [PublicAPI]
        public static bool IsNullOrDisposed(this World world) {
            return world == null || world.IsDisposed;
        }
    }
}
