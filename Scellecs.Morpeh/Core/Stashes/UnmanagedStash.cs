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
    using Unity.IL2CPP.CompilerServices;

    [Il2CppSetOption(Option.NullChecks, false)]
    [Il2CppSetOption(Option.ArrayBoundsChecks, false)]
    [Il2CppSetOption(Option.DivideByZeroChecks, false)]
    public unsafe class UnmanagedStash : Stash {
        internal UnmanagedByteArray data;
        internal UnmanagedByteArray empty;
        internal int elementSize;

        internal UnmanagedStash(World world, TypeInfo typeInfo, Type type, int elementSize, int capacity) : base(world, typeInfo, type, capacity) {
            this.elementSize = elementSize;
            this.data = new UnmanagedByteArray(checked(this.map.capacity * elementSize));
            this.empty = new UnmanagedByteArray(elementSize);
        }

        // elementSize instead of sizeof(T): under IL2CPP generic sharing sizeof(T) is a runtime lookup.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal byte* GetDataPtr(int slotIndex) {
            return this.data.ptr + (long)slotIndex * this.elementSize;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal void GrowData() {
            this.data.Resize(checked(this.map.capacity * this.elementSize));
#if MORPEH_DEBUG
            this.world.newMetrics.stashResizes++;
#endif
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void DisposeData() {
            this.data.Dispose();
            this.empty.Dispose();
        }
    }

    [Il2CppSetOption(Option.NullChecks, false)]
    [Il2CppSetOption(Option.ArrayBoundsChecks, false)]
    [Il2CppSetOption(Option.DivideByZeroChecks, false)]
    public unsafe sealed class UnmanagedStash<T> : UnmanagedStash, IStash where T : unmanaged, IUnmanagedDataComponent {
        public ref T Empty {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => ref *(T*)this.empty.ptr;
        }

        [UnityEngine.Scripting.Preserve]
        internal UnmanagedStash(World world, TypeInfo typeInfo, int capacity = -1) : base(world, typeInfo, typeof(T), sizeof(T), capacity) {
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
                this.GrowData();
            }

            return ref *(T*)this.GetDataPtr(slotIndex);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ref T Add(Entity entity, out bool exist) {
            var slotIndex = this.TryAddSlot(entity, out exist, out var resized);
            if (!exist) {
                if (resized) {
                    this.GrowData();
                }

                return ref *(T*)this.GetDataPtr(slotIndex);
            }

            return ref *(T*)this.empty.ptr;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Add(Entity entity, in T value) {
            var slotIndex = this.AddSlot(entity, out var resized);
            if (resized) {
                this.GrowDataAndSet(slotIndex, value);
                return;
            }

            *(T*)this.GetDataPtr(slotIndex) = value;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ref T Get(Entity entity) {
            var dataIndex = this.GetDataIndex(entity);
            return ref *(T*)this.GetDataPtr(dataIndex);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ref T Get(Entity entity, out bool exist) {
            var dataIndex = this.TryGetDataIndex(entity);
            if (dataIndex >= 0) {
                exist = true;
                return ref *(T*)this.GetDataPtr(dataIndex);
            }

            exist = false;
            return ref *(T*)this.empty.ptr;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Set(Entity entity) {
            var slotIndex = this.SetSlot(entity, out var resized);
            if (resized) {
                this.GrowData();
            }

            *(T*)this.GetDataPtr(slotIndex) = default;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Set(Entity entity, in T value) {
            var slotIndex = this.SetSlot(entity, out var resized);
            if (resized) {
                this.GrowDataAndSet(slotIndex, value);
                return;
            }

            *(T*)this.GetDataPtr(slotIndex) = value;
        }

        // The value is copied first: it can point to the old data, as in stash.Set(b, stash.Get(a)).
        [MethodImpl(MethodImplOptions.NoInlining)]
        private void GrowDataAndSet(int slotIndex, in T value) {
            var copy = value;
            this.GrowData();
            *(T*)this.GetDataPtr(slotIndex) = copy;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Remove(Entity entity) {
            if (this.TryRemoveSlot(entity, out var slotIndex)) {
                *(T*)this.GetDataPtr(slotIndex) = default;
                return true;
            }

            return false;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void RemoveAll() {
            var lastIndex = this.RemoveAllSlots();
            if (lastIndex > 0) {
                this.data.Clear(lastIndex * this.elementSize);
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        void IStash.Clean(Entity entity) {
            if (this.map.Remove(entity.Id, out var slotIndex)) {
                *(T*)this.GetDataPtr(slotIndex) = default;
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
                var toSlotIndex = this.map.GetOrTakeSlot(to.Id, out var exists, out var resized);
                if (!exists) {
                    this.pages = this.map.pages;
                    this.pagesLength = this.map.pagesLength;

                    if (resized) {
                        this.GrowData();
                    }

                    *(T*)this.GetDataPtr(toSlotIndex) = *(T*)this.GetDataPtr(fromSlotIndex);
                    this.world.TransientChangeAddComponent(to.Id, ref this.typeInfo);
                } else if (overwrite) {
                    *(T*)this.GetDataPtr(toSlotIndex) = *(T*)this.GetDataPtr(fromSlotIndex);
                }

                if (this.map.Remove(from.Id, out _)) {
                    *(T*)this.GetDataPtr(fromSlotIndex) = default;
                    this.world.TransientChangeRemoveComponent(from.Id, ref this.typeInfo);
                }
            }
        }

        public IComponent GetBoxed(Entity entity) {
            var dataIndex = this.GetDataIndex(entity);
            return *(T*)this.GetDataPtr(dataIndex);
        }

        public IComponent GetBoxed(Entity entity, out bool exists) {
            var dataIndex = this.TryGetDataIndex(entity);
            if (dataIndex >= 0) {
                exists = true;
                return *(T*)this.GetDataPtr(dataIndex);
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

            this.Set(entity, (T)value);
        }

        public void Dispose() {
            if (this.IsDisposed) {
                return;
            }

            this.world.ThreadSafetyCheck();

            this.DisposeData();
            this.DisposeCore();
        }

        [Il2CppSetOption(Option.NullChecks, false)]
        [Il2CppSetOption(Option.ArrayBoundsChecks, false)]
        [Il2CppSetOption(Option.DivideByZeroChecks, false)]
        public struct Enumerator {
            internal IntSlotMap.Enumerator mapEnumerator;
            internal byte* data;
            internal int elementSize;

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public bool MoveNext() => this.mapEnumerator.MoveNext();

            public ref T Current {
                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                get => ref *(T*)(this.data + (long)this.mapEnumerator.Current * this.elementSize);
            }
        }
    }
}
