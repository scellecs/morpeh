namespace Scellecs.Morpeh {
    using System;
    using System.Runtime.CompilerServices;
    using Collections;
    using Unity.IL2CPP.CompilerServices;

    public delegate void UnmanagedDisposableStashDispose<T>(ref T component) where T : unmanaged, IUnmanagedDisposableComponent;

    public delegate void UnmanagedDisposableStashDisposeAll<T>(UnmanagedDisposableStash<T> stash) where T : unmanaged, IUnmanagedDisposableComponent;

    [Il2CppSetOption(Option.NullChecks, false)]
    [Il2CppSetOption(Option.ArrayBoundsChecks, false)]
    [Il2CppSetOption(Option.DivideByZeroChecks, false)]
    public unsafe sealed class UnmanagedDisposableStash<T> : UnmanagedStash, IStash where T : unmanaged, IUnmanagedDisposableComponent {
        internal UnmanagedDisposableStashDispose<T> dispose;
        internal UnmanagedDisposableStashDisposeAll<T> disposeAll;

        public ref T Empty {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => ref *(T*)this.empty.ptr;
        }

        [UnityEngine.Scripting.Preserve]
        internal UnmanagedDisposableStash(
            World world,
            TypeInfo typeInfo,
            int capacity = -1,
            UnmanagedDisposableStashDispose<T> dispose = null,
            UnmanagedDisposableStashDisposeAll<T> disposeAll = null)
            : base(world, typeInfo, typeof(T), sizeof(T), capacity) {
            this.dispose = dispose;
            this.disposeAll = disposeAll;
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
        private void DisposeSlot(int slotIndex) {
            var dispose = this.dispose;
            if (dispose != null) {
                dispose(ref *(T*)this.GetDataPtr(slotIndex));
            } else {
                (*(T*)this.GetDataPtr(slotIndex)).Dispose();
            }

            *(T*)this.GetDataPtr(slotIndex) = default;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void DisposeAllSlots() {
            if (this.map.length == 0) {
                return;
            }

            var disposeAll = this.disposeAll;
            if (disposeAll != null) {
                disposeAll(this);
            } else {
                foreach (var slotIndex in this.GetSlotEnumerator()) {
                    (*(T*)this.GetDataPtr(slotIndex)).Dispose();
                }
            }

            this.data.Clear(this.map.lastIndex * this.elementSize);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Remove(Entity entity) {
            if (this.TryRemoveSlot(entity, out var slotIndex)) {
                this.DisposeSlot(slotIndex);
                return true;
            }

            return false;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void RemoveAll() {
            this.world.ThreadSafetyCheck();

            this.DisposeAllSlots();
            this.RemoveAllSlots();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        void IStash.Clean(Entity entity) {
            if (this.map.Remove(entity.Id, out var slotIndex)) {
                this.DisposeSlot(slotIndex);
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

            this.DisposeAllSlots();
            this.DisposeData();
            this.DisposeCore();
            this.dispose = null;
            this.disposeAll = null;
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
