namespace Scellecs.Morpeh {
    using System.Runtime.CompilerServices;
    using System.Runtime.InteropServices;
    using JetBrains.Annotations;
    using Scellecs.Morpeh.Collections;
    using Unity.IL2CPP.CompilerServices;

    [Il2CppSetOption(Option.NullChecks, false)]
    [Il2CppSetOption(Option.ArrayBoundsChecks, false)]
    [Il2CppSetOption(Option.DivideByZeroChecks, false)]
    public static class WorldEntityExtensions {
        [PublicAPI]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Entity CreateEntity(this World world) {
            world.ThreadSafetyCheck();

            if (!world.freeEntityIDs.TryPop(out var id)) {
                id = ++world.entitiesLength;
            }

            if (world.entitiesLength >= world.entitiesCapacity) {
                world.ExpandEntities();
            }

            ++world.entitiesCount;
            return world.GetEntityAtIndex(id);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void ExpandEntities(this World world) {
            var newCapacity = HashHelpers.GetCapacity(world.entitiesCapacity) + 1;

            ArrayHelpers.Grow(ref world.entities, newCapacity);
            ArrayHelpers.Grow(ref world.entitiesGens, newCapacity);

            world.dirtyEntities.Resize(newCapacity);
            world.disposedEntities.Resize(newCapacity);

            world.entitiesCapacity = newCapacity;
            world.entityIdLimit    = (uint)(newCapacity - 1);

            var stashes = world.stashes;
            var entitiesGens = world.entitiesGens;
            var entityIdLimit = world.entityIdLimit;
            for (int i = 0, len = stashes.Length; i < len; i++) {
                stashes[i]?.UpdateEntitiesMeta(entitiesGens, entityIdLimit);
            }
        }

        [PublicAPI]
        public static void RemoveEntity(this World world, Entity entity) {
            world.ThreadSafetyCheck();

            if (world.IsDisposed(entity)) {
#if MORPEH_DEBUG
                MLogger.LogError($"You're trying to dispose disposed entity {entity}.");
#endif
                return;
            }

            ref var entityData = ref world.entities[entity.Id];

            world.disposedEntities.Add(entity.Id);

            world.IncrementGeneration(entity.Id);
            --world.entitiesCount;

            var dirtySlot = entityData.dirtySlot;
            if (dirtySlot != 0) {
                world.dirtyEntities.Remove(entity.Id);
                var slot = dirtySlot - 1;
                var buf = world.dirtyBuffer;
                var addedCount = buf.addedCounts[slot];
                if (addedCount > 0) {
                    var addedArr = buf.GetAddedBuffer(slot, addedCount, out var addedOffset);
                    var stashes = world.stashes;
                    var stashesLen = stashes.Length;
                    for (var i = 0; i < addedCount; i++) {
                        var typeId = addedArr[addedOffset + i];
                        if ((uint)typeId < (uint)stashesLen) {
                            stashes[typeId]?.Clean(entity);
                        }
                    }
                }
                entityData.dirtySlot = 0;
            }

            var currentArchetype = entityData.currentArchetype;
            if (currentArchetype != null) {
                var ids = currentArchetype.componentIds;
                var stashes = world.stashes;
                var stashesLen = stashes.Length;
                for (int i = 0, len = currentArchetype.componentIdsLength; i < len; i++) {
                    var typeId = ids[i];
                    if ((uint)typeId < (uint)stashesLen) {
                        stashes[typeId]?.Clean(entity);
                    }
                }
            }
        }

        [PublicAPI]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsDisposed(this World world, Entity entity) {
            world.ThreadSafetyCheck();

            var id = entity.Id;
            if ((uint)(id - 1) >= world.entityIdLimit) {
                return true;
            }
#if NET5_0_OR_GREATER
            var gen = Unsafe.Add(ref MemoryMarshal.GetArrayDataReference(world.entitiesGens), (nint)(uint)id);
#else
            var gen = world.entitiesGens[id];
#endif
            return (uint)((ulong)entity.value >> 32) != (((uint)gen << 16) | world.worldTag);
        }

        [PublicAPI]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool Has(this World world, Entity entity) {
            world.ThreadSafetyCheck();

            var id = entity.Id;
            if ((uint)(id - 1) >= world.entityIdLimit) {
                return false;
            }
#if NET5_0_OR_GREATER
            var gen = Unsafe.Add(ref MemoryMarshal.GetArrayDataReference(world.entitiesGens), (nint)(uint)id);
#else
            var gen = world.entitiesGens[id];
#endif
            return (uint)((ulong)entity.value >> 32) == (((uint)gen << 16) | world.worldTag);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static Entity GetEntityAtIndex(this World world, int entityId) {
            return new Entity(world.identifier, world.generation, entityId, world.entitiesGens[entityId]);
        }
    }
}
