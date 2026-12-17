#if UNITY_EDITOR
#define MORPEH_DEBUG
#endif
#if !MORPEH_DEBUG
#define MORPEH_DEBUG_DISABLED
#endif

namespace Scellecs.Morpeh {
    using System;
    using System.Runtime.CompilerServices;
    using Collections;
    using JetBrains.Annotations;
    using Unity.IL2CPP.CompilerServices;

    [Il2CppSetOption(Option.NullChecks, false)]
    [Il2CppSetOption(Option.ArrayBoundsChecks, false)]
    [Il2CppSetOption(Option.DivideByZeroChecks, false)]
    public static class EntityExtensions {
#if !MORPEH_STRICT_MODE
        [Obsolete("This method is slow and doesn't have a Stash-based alternative. Consider doing manual migration of required components.")]
#endif
        public static void MigrateTo(this Entity from, Entity to, bool overwrite = true) {
#if MORPEH_DEBUG
            if (from.IsNullOrDisposed()) {
                InvalidMigrateOperationException.ThrowDisposedEntityFrom(from);
            }
            
            if (to.IsNullOrDisposed()) {
                InvalidMigrateOperationException.ThrowDisposedEntityTo(to);
            }
#endif
            var world = from.GetWorld();
            ref var fromEntityData = ref world.entities[from.Id];

            var dirtySlot = fromEntityData.dirtySlot;
            var addedCount = 0;
            var removedCount = 0;
            int[] addedArr = null;
            int addedOffset = 0;
            int[] removedArr = null;
            int removedOffset = 0;
            if (dirtySlot > 0) {
                var slot = dirtySlot - 1;
                var buf = world.dirtyBuffer;
                addedCount = buf.addedCounts[slot];
                removedCount = buf.removedCounts[slot];
                if (addedCount > 0) {
                    addedArr = buf.GetAddedBuffer(slot, addedCount, out addedOffset);
                }
                if (removedCount > 0) {
                    removedArr = buf.GetRemovedBuffer(slot, removedCount, out removedOffset);
                }
            }

            Span<int> addedComponents = stackalloc int[addedCount];
            for (var i = 0; i < addedCount; i++) {
                addedComponents[i] = addedArr[addedOffset + i];
            }

            Span<int> removedComponents = stackalloc int[removedCount];
            for (var i = 0; i < removedCount; i++) {
                removedComponents[i] = removedArr[removedOffset + i];
            }
            
            // Migrate all newly added components from transient archetype
            
            foreach (var typeId in addedComponents) {
                world.GetExistingStash(typeId)?.Migrate(from, to, overwrite);
            }

            if (fromEntityData.currentArchetype == null) {
                return;
            }
            
            // Migrate all components that are not removed from the source entity from current archetype
            
            foreach (var typeId in fromEntityData.currentArchetype.components) {
                var wasRemoved = false;
                
                foreach (var removedTypeId in removedComponents) {
                    if (typeId != removedTypeId) {
                        continue;
                    }
                    
                    wasRemoved = true;
                    break;
                }
                
                if (wasRemoved) {
                    continue;
                }
                
                world.GetExistingStash(typeId)?.Migrate(from, to, overwrite);
            }
        }

#if !MORPEH_SUPPRESS_OBSOLETE
        [Obsolete("[MORPEH] Use World.RemoveEntity() instead.")]
#endif
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void Dispose(this Entity entity) {
            entity.GetWorld()?.RemoveEntity(entity);
        }
#if !MORPEH_SUPPRESS_OBSOLETE
        [Obsolete("[MORPEH] Use World.IsDisposed() instead.")]
#endif
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsDisposed(this Entity entity) {
            if (entity == default) {
                return true;
            }
            
            var world = entity.GetWorld();
            return world == null || world.IsDisposed(entity);
        }
#if !MORPEH_SUPPRESS_OBSOLETE
        [Obsolete("[MORPEH] Use World.IsDisposed() instead. This is the same as IsDisposed() but with a different name for compatibility.")]
#endif
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsNullOrDisposed(this Entity entity) {
            return entity.IsDisposed();
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static World GetWorld(this Entity entity) {
            var worldId = entity.WorldId;

            if (worldId < 0 || worldId >= WorldConstants.MAX_WORLDS_COUNT) {
                return null;
            }

            var index = World.worldsIndices[worldId];

            if (index == 0) {
                return null;
            }

            var world = World.worlds[index - 1];

            if (entity.WorldGeneration != World.worldsGens[worldId]) {
                return null;
            }

            return world;
        }
    }
}
