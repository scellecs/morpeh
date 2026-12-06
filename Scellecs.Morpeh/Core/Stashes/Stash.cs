#if UNITY_EDITOR
#define MORPEH_DEBUG
#endif
#if !MORPEH_DEBUG
#define MORPEH_DEBUG_DISABLED
#endif

namespace Scellecs.Morpeh {
    using System;
    using System.Runtime.CompilerServices;
    using System.Runtime.InteropServices;
    using Collections;
    using JetBrains.Annotations;
    using Unity.IL2CPP.CompilerServices;
    using UnityEngine;

    [Il2CppSetOption(Option.NullChecks, false)]
    [Il2CppSetOption(Option.ArrayBoundsChecks, false)]
    [Il2CppSetOption(Option.DivideByZeroChecks, false)]
    public unsafe sealed class Stash<T> : IStash where T : struct, IComponent {
        public T[] data;
        internal int** pages;
        internal int pagesLength;
#if !NET5_0_OR_GREATER
        internal uint entityIdLimit;
        internal uint worldTag;
        internal ushort[] entitiesGens;
#endif
        internal World world;
        internal IntSlotMap map;
        private TypeInfo typeInfo;
        private Type type;
        internal T empty;

        [PublicAPI]
        public bool IsDisposed;

        [PublicAPI]
        public Type Type {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => this.type;
        }

        [PublicAPI]
        public int Length {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => this.map.length;
        }

        public ref T Empty {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => ref this.empty;
        }

        [UnityEngine.Scripting.Preserve]
        internal Stash(World world, TypeInfo typeInfo, int capacity = -1) {
            this.world = world;
            this.typeInfo = typeInfo;
#if !NET5_0_OR_GREATER
            this.entitiesGens = world.entitiesGens;
            this.entityIdLimit = world.entityIdLimit;
            this.worldTag = world.worldTag;
#endif

            this.map = new IntSlotMap(capacity < 0 ? StashConstants.DEFAULT_COMPONENTS_CAPACITY : capacity);
            this.pages = this.map.pages;
            this.pagesLength = this.map.pagesLength;
            this.data = new T[this.map.capacity];

            this.empty = default;

            this.type = typeof(T);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private bool IsEntityDisposed(Entity entity) {
#if NET5_0_OR_GREATER
            return this.world.IsDisposed(entity);
#else
            var id = entity.Id;
            if ((uint)(id - 1) >= this.entityIdLimit) {
                return true;
            }
            var gen = this.entitiesGens[id];
            return (uint)((ulong)entity.value >> 32) != (((uint)gen << 16) | this.worldTag);
#endif
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        void IStash.UpdateEntitiesMeta(ushort[] entitiesGens, uint entityIdLimit) {
#if !NET5_0_OR_GREATER
            this.entitiesGens = entitiesGens;
            this.entityIdLimit = entityIdLimit;
#endif
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ref T Add(Entity entity) {
            this.world.ThreadSafetyCheck();

            if (this.IsEntityDisposed(entity)) {
                InvalidAddOperationException.ThrowDisposedEntity(entity, this.type);
            }

            var slotIndex = this.map.GetOrTakeSlot(entity.Id, out var exists, out var resized);
            if (exists) {
                InvalidAddOperationException.ThrowAlreadyExists(entity, this.type);
            } else {
                this.pages = this.map.pages;
                this.pagesLength = this.map.pagesLength;

                if (resized) {
                    ArrayHelpers.GrowNonInlined(ref this.data, this.map.capacity);
#if MORPEH_DEBUG
                    this.world.newMetrics.stashResizes++;
#endif
                }

                this.world.TransientChangeAddComponent(entity.Id, ref this.typeInfo);
            }

#if NET5_0_OR_GREATER
            return ref Unsafe.Add(ref MemoryMarshal.GetArrayDataReference(this.data), (nint)(uint)slotIndex);
#else
            return ref this.data[slotIndex];
#endif
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ref T Add(Entity entity, out bool exist) {
            this.world.ThreadSafetyCheck();

            if (this.IsEntityDisposed(entity)) {
                InvalidAddOperationException.ThrowDisposedEntity(entity, this.type);
            }

            var slotIndex = this.map.GetOrTakeSlot(entity.Id, out var exists, out var resized);
            if (!exists) {
                this.pages = this.map.pages;
                this.pagesLength = this.map.pagesLength;

                if (resized) {
                    ArrayHelpers.GrowNonInlined(ref this.data, this.map.capacity);
#if MORPEH_DEBUG
                    this.world.newMetrics.stashResizes++;
#endif
                }

                this.world.TransientChangeAddComponent(entity.Id, ref this.typeInfo);

                exist = false;
#if NET5_0_OR_GREATER
                return ref Unsafe.Add(ref MemoryMarshal.GetArrayDataReference(this.data), (nint)(uint)slotIndex);
#else
                return ref this.data[slotIndex];
#endif
            }

            exist = true;
            return ref this.empty;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Add(Entity entity, in T value) {
            this.world.ThreadSafetyCheck();

            if (this.IsEntityDisposed(entity)) {
                InvalidAddOperationException.ThrowDisposedEntity(entity, this.type);
            }

            var slotIndex = this.map.GetOrTakeSlot(entity.Id, out var exists, out var resized);
            if (exists) {
                InvalidAddOperationException.ThrowAlreadyExists(entity, this.type);
            } else {
                this.pages = this.map.pages;
                this.pagesLength = this.map.pagesLength;

                if (resized) {
                    ArrayHelpers.GrowNonInlined(ref this.data, this.map.capacity);
#if MORPEH_DEBUG
                    this.world.newMetrics.stashResizes++;
#endif
                }

#if NET5_0_OR_GREATER
                Unsafe.Add(ref MemoryMarshal.GetArrayDataReference(this.data), (nint)(uint)slotIndex) = value;
#else
                this.data[slotIndex] = value;
#endif
                this.world.TransientChangeAddComponent(entity.Id, ref this.typeInfo);
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ref T Get(Entity entity) {
            this.world.ThreadSafetyCheck();

            if (this.IsEntityDisposed(entity)) {
                InvalidGetOperationException.ThrowDisposedEntity(entity, this.type);
            }

            var id = entity.Id;
            var pageIndex = (uint)id >> IntSlotMap.PAGE_SHIFT;
            if (pageIndex < (uint)this.pagesLength) {
                var dataIndex = this.pages[pageIndex][id & IntSlotMap.PAGE_MASK] - 1;
                if (dataIndex >= 0) {
#if NET5_0_OR_GREATER
                    return ref Unsafe.Add(ref MemoryMarshal.GetArrayDataReference(this.data), (nint)(uint)dataIndex);
#else
                    return ref this.data[dataIndex];
#endif
                }
            }

            InvalidGetOperationException.ThrowMissing(entity, this.type);
            return ref this.empty;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ref T Get(Entity entity, out bool exist) {
            this.world.ThreadSafetyCheck();

            if (this.IsEntityDisposed(entity)) {
                InvalidGetOperationException.ThrowDisposedEntity(entity, this.type);
            }

            var id = entity.Id;
            var pageIndex = (uint)id >> IntSlotMap.PAGE_SHIFT;
            if (pageIndex < (uint)this.pagesLength) {
                var dataIndex = this.pages[pageIndex][id & IntSlotMap.PAGE_MASK] - 1;
                if (dataIndex >= 0) {
                    exist = true;
#if NET5_0_OR_GREATER
                    return ref Unsafe.Add(ref MemoryMarshal.GetArrayDataReference(this.data), (nint)(uint)dataIndex);
#else
                    return ref this.data[dataIndex];
#endif
                }
            }

            exist = false;
            return ref this.empty;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Set(Entity entity) {
            this.world.ThreadSafetyCheck();

            if (this.IsEntityDisposed(entity)) {
                InvalidSetOperationException.ThrowDisposedEntity(entity, this.type);
            }

            var slotIndex = this.map.GetOrTakeSlot(entity.Id, out var exists, out var resized);
            if (!exists) {
                this.pages = this.map.pages;
                this.pagesLength = this.map.pagesLength;

                if (resized) {
                    ArrayHelpers.GrowNonInlined(ref this.data, this.map.capacity);
#if MORPEH_DEBUG
                    this.world.newMetrics.stashResizes++;
#endif
                }

                this.world.TransientChangeAddComponent(entity.Id, ref this.typeInfo);
            }

#if NET5_0_OR_GREATER
            Unsafe.Add(ref MemoryMarshal.GetArrayDataReference(this.data), (nint)(uint)slotIndex) = default;
#else
            this.data[slotIndex] = default;
#endif
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Set(Entity entity, in T value) {
            this.world.ThreadSafetyCheck();

            if (this.IsEntityDisposed(entity)) {
                InvalidSetOperationException.ThrowDisposedEntity(entity, this.type);
            }

            var slotIndex = this.map.GetOrTakeSlot(entity.Id, out var exists, out var resized);
            if (!exists) {
                this.pages = this.map.pages;
                this.pagesLength = this.map.pagesLength;

                if (resized) {
                    ArrayHelpers.GrowNonInlined(ref this.data, this.map.capacity);
#if MORPEH_DEBUG
                    this.world.newMetrics.stashResizes++;
#endif
                }

                this.world.TransientChangeAddComponent(entity.Id, ref this.typeInfo);
            }

#if NET5_0_OR_GREATER
            Unsafe.Add(ref MemoryMarshal.GetArrayDataReference(this.data), (nint)(uint)slotIndex) = value;
#else
            this.data[slotIndex] = value;
#endif
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Remove(Entity entity) {
            this.world.ThreadSafetyCheck();

            if (this.IsEntityDisposed(entity)) {
                InvalidRemoveOperationException.ThrowDisposedEntity(entity, this.type);
            }

            if (this.map.Remove(entity.Id, out var slotIndex)) {
                this.world.TransientChangeRemoveComponent(entity.Id, ref this.typeInfo);
#if NET5_0_OR_GREATER
                Unsafe.Add(ref MemoryMarshal.GetArrayDataReference(this.data), (nint)(uint)slotIndex) = default;
#else
                this.data[slotIndex] = default;
#endif
                return true;
            }

            return false;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void RemoveAll() {
            this.world.ThreadSafetyCheck();

            foreach (var slotIndex in this.map) {
                this.data[slotIndex] = default;

                var entityId = this.map.GetKeyBySlotIndex(slotIndex);
                this.world.TransientChangeRemoveComponent(entityId, ref this.typeInfo);
            }

            this.map.Clear();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        void IStash.Clean(Entity entity) {
            if (this.map.Remove(entity.Id, out var slotIndex)) {
#if NET5_0_OR_GREATER
                Unsafe.Add(ref MemoryMarshal.GetArrayDataReference(this.data), (nint)(uint)slotIndex) = default;
#else
                this.data[slotIndex] = default;
#endif
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Migrate(Entity from, Entity to, bool overwrite = true) {
            this.world.ThreadSafetyCheck();

            if (this.IsEntityDisposed(from)) {
                InvalidMigrateOperationException.ThrowDisposedEntityFrom(from, this.type);
            }

            if (this.IsEntityDisposed(to)) {
                InvalidMigrateOperationException.ThrowDisposedEntityTo(to, this.type);
            }

            if (this.map.TryGetIndex(from.Id, out var fromSlotIndex)) {
                ref var component = ref this.data[fromSlotIndex];

                var toSlotIndex = this.map.GetOrTakeSlot(to.Id, out var exists, out var resized);
                if (!exists) {
                    this.pages = this.map.pages;
                    this.pagesLength = this.map.pagesLength;

                    if (resized) {
                        ArrayHelpers.GrowNonInlined(ref this.data, this.map.capacity);
#if MORPEH_DEBUG
                        this.world.newMetrics.stashResizes++;
#endif
                    }

                    this.data[toSlotIndex] = component;
                    this.world.TransientChangeAddComponent(to.Id, ref this.typeInfo);
                } else if (overwrite) {
                    this.data[toSlotIndex] = component;
                }

                if (this.map.Remove(from.Id, out _)) {
                    this.data[fromSlotIndex] = default;
                    this.world.TransientChangeRemoveComponent(from.Id, ref this.typeInfo);
                }
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Has(Entity entity) {
            this.world.ThreadSafetyCheck();

            if (this.IsEntityDisposed(entity)) {
                InvalidHasOperationException.ThrowDisposedEntity(entity, this.type);
            }

            var id = entity.Id;
            var pageIndex = (uint)id >> IntSlotMap.PAGE_SHIFT;
            return pageIndex < (uint)this.pagesLength && this.pages[pageIndex][id & IntSlotMap.PAGE_MASK] != 0;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool IsEmpty() {
            this.world.ThreadSafetyCheck();

            return this.map.length == 0;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool IsNotEmpty() {
            this.world.ThreadSafetyCheck();

            return this.map.length != 0;
        }

        public IComponent GetBoxed(Entity entity) {
            this.world.ThreadSafetyCheck();

            if (this.IsEntityDisposed(entity)) {
                InvalidGetOperationException.ThrowDisposedEntity(entity, this.type);
            }

            if (this.map.TryGetIndex(entity.Id, out var dataIndex)) {
                return this.data[dataIndex];
            }

            InvalidGetOperationException.ThrowMissing(entity, this.type);
            return null;
        }

        public IComponent GetBoxed(Entity entity, out bool exists) {
            this.world.ThreadSafetyCheck();

            if (this.IsEntityDisposed(entity)) {
                InvalidGetOperationException.ThrowDisposedEntity(entity, this.type);
            }

            if (this.map.TryGetIndex(entity.Id, out var dataIndex)) {
                exists = true;
                return this.data[dataIndex];
            }

            exists = false;
            return null;
        }

        public void SetBoxed(Entity entity, IComponent value) {
            this.world.ThreadSafetyCheck();

            if (this.IsEntityDisposed(entity)) {
                InvalidSetOperationException.ThrowDisposedEntity(entity, this.type);
            }

            if (!(value is T)) {
                InvalidSetOperationException.ThrowInvalidComponentType(entity, this.type, value.GetType());
            }

            var slotIndex = this.map.GetOrTakeSlot(entity.Id, out var exists, out var resized);
            if (!exists) {
                this.pages = this.map.pages;
                this.pagesLength = this.map.pagesLength;

                if (resized) {
                    ArrayHelpers.GrowNonInlined(ref this.data, this.map.capacity);
#if MORPEH_DEBUG
                    this.world.newMetrics.stashResizes++;
#endif
                }

                this.world.TransientChangeAddComponent(entity.Id, ref this.typeInfo);
            }

            this.data[slotIndex] = (T)value;
        }

        public void Dispose() {
            if (this.IsDisposed) {
                return;
            }

            this.world.ThreadSafetyCheck();

            if (this.world != null) {
                StashCache<T>.Clear(this.world.identifier);
            }

            foreach (var slotIndex in this.map) {
                this.data[slotIndex] = default;
            }

            this.world = null;
            this.typeInfo = default;
#if !NET5_0_OR_GREATER
            this.entitiesGens = null;
            this.entityIdLimit = 0;
#endif

            this.map.Dispose();
            this.map = null;
            this.pages = null;
            this.pagesLength = 0;
            this.data = null;
            this.empty = default;

            this.IsDisposed = true;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Enumerator GetEnumerator() {
            Enumerator e;
            e.mapEnumerator = this.map.GetEnumerator();
            e.data = this.data;
            return e;
        }

        [Il2CppSetOption(Option.NullChecks, false)]
        [Il2CppSetOption(Option.ArrayBoundsChecks, false)]
        [Il2CppSetOption(Option.DivideByZeroChecks, false)]
        public struct Enumerator {
            internal IntSlotMap.Enumerator mapEnumerator;
            internal T[] data;

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public bool MoveNext() => this.mapEnumerator.MoveNext();

            public ref T Current {
                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                get => ref this.data[this.mapEnumerator.Current];
            }
        }
    }
}
