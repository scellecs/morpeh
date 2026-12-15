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
    using Unity.IL2CPP.CompilerServices;

    public delegate void DisposableStashDisposeAt(object data, int index);

    public delegate void DisposableStashDisposeAll(object data, Stash stash);

    [Il2CppSetOption(Option.NullChecks, false)]
    [Il2CppSetOption(Option.ArrayBoundsChecks, false)]
    [Il2CppSetOption(Option.DivideByZeroChecks, false)]
    public unsafe class DisposableStash : Stash {
        internal DisposableStashDisposeAt disposeAt;
        internal DisposableStashDisposeAll disposeAll;

        internal DisposableStash(
            World world,
            TypeInfo typeInfo,
            Type type,
            int capacity,
            DisposableStashDisposeAt disposeAt,
            DisposableStashDisposeAll disposeAll)
            : base(world, typeInfo, type, capacity) {
            this.disposeAt = disposeAt;
            this.disposeAll = disposeAll;
        }
    }

    [Il2CppSetOption(Option.NullChecks, false)]
    [Il2CppSetOption(Option.ArrayBoundsChecks, false)]
    [Il2CppSetOption(Option.DivideByZeroChecks, false)]
    public unsafe sealed class DisposableStash<T> : DisposableStash, IStash where T : struct, IDisposableComponent {
        public T[] data;
        internal T empty;

        public ref T Empty {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => ref this.empty;
        }

        [UnityEngine.Scripting.Preserve]
        internal DisposableStash(
            World world,
            TypeInfo typeInfo,
            int capacity = -1,
            DisposableStashDisposeAt disposeAt = null,
            DisposableStashDisposeAll disposeAll = null)
            : base(world, typeInfo, typeof(T), capacity, disposeAt, disposeAll) {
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

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void DisposeSlotFallback(int slotIndex) {
            this.data[slotIndex].Dispose();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void RemoveAllFallback() {
            var lastIndex = this.map.lastIndex;
            if (lastIndex > 0) {
                var slots = this.map.slots.ptr;
                var world = this.world;
                for (var i = 0; i < lastIndex; ++i) {
                    var entityId = slots[i] - 1;
                    if (entityId >= 0) {
                        this.data[i].Dispose();
                        world.TransientChangeRemoveComponent(entityId, ref this.typeInfo);
                    }
                }

                Array.Clear(this.data, 0, lastIndex);
                this.map.Clear();
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void DisposeAllFallback() {
            var lastIndex = this.map.lastIndex;
            if (lastIndex > 0) {
                var slots = this.map.slots.ptr;
                for (var i = 0; i < lastIndex; ++i) {
                    if (slots[i] - 1 >= 0) {
                        this.data[i].Dispose();
                    }
                }

                Array.Clear(this.data, 0, lastIndex);
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Remove(Entity entity) {
            if (this.TryRemoveSlot(entity, out var slotIndex)) {
                var disposeAt = this.disposeAt;
                if (disposeAt != null) {
                    disposeAt(this.data, slotIndex);
                } else {
                    this.DisposeSlotFallback(slotIndex);
                }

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
            var disposeAll = this.disposeAll;
            if (disposeAll != null) {
                this.world.ThreadSafetyCheck();
                if (this.map.lastIndex > 0) {
                    disposeAll(this.data, this);
                    var lastIndex = this.RemoveAllSlots();
                    Array.Clear(this.data, 0, lastIndex);
                }
            } else {
                this.world.ThreadSafetyCheck();
                this.RemoveAllFallback();
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        void IStash.Clean(Entity entity) {
            if (this.map.Remove(entity.Id, out var slotIndex)) {
                var disposeAt = this.disposeAt;
                if (disposeAt != null) {
                    disposeAt(this.data, slotIndex);
                } else {
                    this.DisposeSlotFallback(slotIndex);
                }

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
                DisposableStashCache<T>.Clear(this.world.identifier);
            }

            var disposeAll = this.disposeAll;
            if (disposeAll != null) {
                var lastIndex = this.map.lastIndex;
                if (lastIndex > 0) {
                    disposeAll(this.data, this);
                    Array.Clear(this.data, 0, lastIndex);
                }
            } else {
                this.DisposeAllFallback();
            }

            this.DisposeCore();
            this.disposeAt = null;
            this.disposeAll = null;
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
