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

    [Il2CppSetOption(Option.NullChecks, false)]
    [Il2CppSetOption(Option.ArrayBoundsChecks, false)]
    [Il2CppSetOption(Option.DivideByZeroChecks, false)]
    public unsafe class Stash {
        internal int** pages;
        internal int pagesLength;
#if !NET5_0_OR_GREATER
        internal uint entityIdLimit;
        internal uint worldTag;
        internal ushort[] entitiesGens;
#endif
        internal World world;
        internal IntSlotMap map;
        internal TypeInfo typeInfo;
        internal Type type;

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

        internal Stash(World world, TypeInfo typeInfo, Type type, int capacity) {
            this.world = world;
            this.typeInfo = typeInfo;
            this.type = type;
#if !NET5_0_OR_GREATER
            this.entitiesGens = world.entitiesGens;
            this.entityIdLimit = world.entityIdLimit;
            this.worldTag = world.worldTag;
#endif

            this.map = new IntSlotMap(capacity < 0 ? StashConstants.DEFAULT_COMPONENTS_CAPACITY : capacity);
            this.pages = this.map.pages;
            this.pagesLength = this.map.pagesLength;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal bool IsEntityDisposed(Entity entity) {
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
        internal void UpdateEntitiesMetaCore(ushort[] entitiesGens, uint entityIdLimit) {
#if !NET5_0_OR_GREATER
            this.entitiesGens = entitiesGens;
            this.entityIdLimit = entityIdLimit;
#endif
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

        [PublicAPI]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public SlotEnumerator GetSlotEnumerator() {
            SlotEnumerator e;
            e.slots = this.map.slots.ptr;
            e.lastIndex = this.map.lastIndex;
            e.index = 0;
            e.current = default;
            return e;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal int GetDataIndex(Entity entity) {
            this.world.ThreadSafetyCheck();

            if (this.IsEntityDisposed(entity)) {
                InvalidGetOperationException.ThrowDisposedEntity(entity, this.type);
            }

            var id = entity.Id;
            var pageIndex = (uint)id >> IntSlotMap.PAGE_SHIFT;
            if (pageIndex < (uint)this.pagesLength) {
                var dataIndex = this.pages[pageIndex][id & IntSlotMap.PAGE_MASK] - 1;
                if (dataIndex >= 0) {
                    return dataIndex;
                }
            }

            InvalidGetOperationException.ThrowMissing(entity, this.type);
            return -1;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal int TryGetDataIndex(Entity entity) {
            this.world.ThreadSafetyCheck();

            if (this.IsEntityDisposed(entity)) {
                InvalidGetOperationException.ThrowDisposedEntity(entity, this.type);
            }

            var id = entity.Id;
            var pageIndex = (uint)id >> IntSlotMap.PAGE_SHIFT;
            if (pageIndex < (uint)this.pagesLength) {
                var dataIndex = this.pages[pageIndex][id & IntSlotMap.PAGE_MASK] - 1;
                if (dataIndex >= 0) {
                    return dataIndex;
                }
            }

            return -1;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal int AddSlot(Entity entity, out bool resized) {
            this.world.ThreadSafetyCheck();

            if (this.IsEntityDisposed(entity)) {
                InvalidAddOperationException.ThrowDisposedEntity(entity, this.type);
            }

            var slotIndex = this.map.GetOrTakeSlot(entity.Id, out var exists, out resized);
            if (exists) {
                InvalidAddOperationException.ThrowAlreadyExists(entity, this.type);
            } else {
                this.pages = this.map.pages;
                this.pagesLength = this.map.pagesLength;
                this.world.TransientChangeAddComponent(entity.Id, ref this.typeInfo);
            }

            return slotIndex;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal int TryAddSlot(Entity entity, out bool exist, out bool resized) {
            this.world.ThreadSafetyCheck();

            if (this.IsEntityDisposed(entity)) {
                InvalidAddOperationException.ThrowDisposedEntity(entity, this.type);
            }

            var slotIndex = this.map.GetOrTakeSlot(entity.Id, out var exists, out resized);
            if (!exists) {
                this.pages = this.map.pages;
                this.pagesLength = this.map.pagesLength;
                this.world.TransientChangeAddComponent(entity.Id, ref this.typeInfo);
                exist = false;
                return slotIndex;
            }

            exist = true;
            return -1;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal int SetSlot(Entity entity, out bool resized) {
            this.world.ThreadSafetyCheck();

            if (this.IsEntityDisposed(entity)) {
                InvalidSetOperationException.ThrowDisposedEntity(entity, this.type);
            }

            var slotIndex = this.map.GetOrTakeSlot(entity.Id, out var exists, out resized);
            if (!exists) {
                this.pages = this.map.pages;
                this.pagesLength = this.map.pagesLength;
                this.world.TransientChangeAddComponent(entity.Id, ref this.typeInfo);
            }

            return slotIndex;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal bool TryRemoveSlot(Entity entity, out int slotIndex) {
            this.world.ThreadSafetyCheck();

            if (this.IsEntityDisposed(entity)) {
                InvalidRemoveOperationException.ThrowDisposedEntity(entity, this.type);
            }

            if (this.map.Remove(entity.Id, out slotIndex)) {
                this.world.TransientChangeRemoveComponent(entity.Id, ref this.typeInfo);
                return true;
            }

            return false;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal int RemoveAllSlots() {
            this.world.ThreadSafetyCheck();

            var lastIndex = this.map.lastIndex;
            if (lastIndex > 0) {
                var slots = this.map.slots.ptr;
                var world = this.world;
                for (var i = 0; i < lastIndex; ++i) {
                    var entityId = slots[i] - 1;
                    if (entityId >= 0) {
                        world.TransientChangeRemoveComponent(entityId, ref this.typeInfo);
                    }
                }

                this.map.Clear();
            }

            return lastIndex;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void DisposeCore() {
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
            this.IsDisposed = true;
        }

        [Il2CppSetOption(Option.NullChecks, false)]
        [Il2CppSetOption(Option.ArrayBoundsChecks, false)]
        [Il2CppSetOption(Option.DivideByZeroChecks, false)]
        public unsafe struct SlotEnumerator {
            internal int* slots;
            internal int lastIndex;
            internal int index;
            internal int current;

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public bool MoveNext() {
                var slots = this.slots;
                var lastIndex = this.lastIndex;
                for (var idx = this.index; idx < lastIndex; ++idx) {
                    if (slots[idx] - 1 < 0) {
                        continue;
                    }

                    this.current = idx;
                    this.index = idx + 1;
                    return true;
                }

                this.index = lastIndex + 1;
                this.current = default;
                return false;
            }

            public int Current {
                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                get => this.current;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public SlotEnumerator GetEnumerator() => this;
        }
    }

    [Il2CppSetOption(Option.NullChecks, false)]
    [Il2CppSetOption(Option.ArrayBoundsChecks, false)]
    [Il2CppSetOption(Option.DivideByZeroChecks, false)]
    public unsafe sealed class Stash<T> : Stash, IStash where T : struct, IComponent {
        public T[] data;
        internal T empty;

        public ref T Empty {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => ref this.empty;
        }

        [UnityEngine.Scripting.Preserve]
        internal Stash(World world, TypeInfo typeInfo, int capacity = -1) : base(world, typeInfo, typeof(T), capacity) {
            this.data = new T[this.map.capacity];
            this.empty = default;
        }

        Type IStash.Type {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => this.type;
        }

        int IStash.Length {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => this.map.length;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        bool IStash.IsEmpty() => this.IsEmpty();

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        bool IStash.IsNotEmpty() => this.IsNotEmpty();

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        bool IStash.Has(Entity entity) => this.Has(entity);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        void IStash.UpdateEntitiesMeta(ushort[] entitiesGens, uint entityIdLimit) {
            this.UpdateEntitiesMetaCore(entitiesGens, entityIdLimit);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ref T Add(Entity entity) {
            var slotIndex = this.AddSlot(entity, out var resized);
            if (resized) {
                ArrayHelpers.GrowNonInlined(ref this.data, this.map.capacity);
#if MORPEH_DEBUG
                this.world.newMetrics.stashResizes++;
#endif
            }

#if NET5_0_OR_GREATER
            return ref Unsafe.Add(ref MemoryMarshal.GetArrayDataReference(this.data), (nint)(uint)slotIndex);
#else
            return ref this.data[slotIndex];
#endif
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ref T Add(Entity entity, out bool exist) {
            var slotIndex = this.TryAddSlot(entity, out exist, out var resized);
            if (!exist) {
                if (resized) {
                    ArrayHelpers.GrowNonInlined(ref this.data, this.map.capacity);
#if MORPEH_DEBUG
                    this.world.newMetrics.stashResizes++;
#endif
                }

#if NET5_0_OR_GREATER
                return ref Unsafe.Add(ref MemoryMarshal.GetArrayDataReference(this.data), (nint)(uint)slotIndex);
#else
                return ref this.data[slotIndex];
#endif
            }

            return ref this.empty;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Add(Entity entity, in T value) {
            var slotIndex = this.AddSlot(entity, out var resized);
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
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ref T Get(Entity entity) {
            var dataIndex = this.GetDataIndex(entity);
#if NET5_0_OR_GREATER
            return ref Unsafe.Add(ref MemoryMarshal.GetArrayDataReference(this.data), (nint)(uint)dataIndex);
#else
            return ref this.data[dataIndex];
#endif
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ref T Get(Entity entity, out bool exist) {
            var dataIndex = this.TryGetDataIndex(entity);
            if (dataIndex >= 0) {
                exist = true;
#if NET5_0_OR_GREATER
                return ref Unsafe.Add(ref MemoryMarshal.GetArrayDataReference(this.data), (nint)(uint)dataIndex);
#else
                return ref this.data[dataIndex];
#endif
            }

            exist = false;
            return ref this.empty;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Set(Entity entity) {
            var slotIndex = this.SetSlot(entity, out var resized);
            if (resized) {
                ArrayHelpers.GrowNonInlined(ref this.data, this.map.capacity);
#if MORPEH_DEBUG
                this.world.newMetrics.stashResizes++;
#endif
            }

#if NET5_0_OR_GREATER
            Unsafe.Add(ref MemoryMarshal.GetArrayDataReference(this.data), (nint)(uint)slotIndex) = default;
#else
            this.data[slotIndex] = default;
#endif
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Set(Entity entity, in T value) {
            var slotIndex = this.SetSlot(entity, out var resized);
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
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Remove(Entity entity) {
            if (this.TryRemoveSlot(entity, out var slotIndex)) {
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
            var lastIndex = this.RemoveAllSlots();
            if (lastIndex > 0) {
                Array.Clear(this.data, 0, lastIndex);
            }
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

        public IComponent GetBoxed(Entity entity) {
            var dataIndex = this.GetDataIndex(entity);
            return this.data[dataIndex];
        }

        public IComponent GetBoxed(Entity entity, out bool exists) {
            var dataIndex = this.TryGetDataIndex(entity);
            if (dataIndex >= 0) {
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

            if (this.map.lastIndex > 0) {
                Array.Clear(this.data, 0, this.map.lastIndex);
            }

            this.DisposeCore();
            this.data = null;
            this.empty = default;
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
