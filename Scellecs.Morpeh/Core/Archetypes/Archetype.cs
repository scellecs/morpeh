namespace Scellecs.Morpeh {
    using System;
    using System.Runtime.CompilerServices;
    using Unity.IL2CPP.CompilerServices;
    using Scellecs.Morpeh.Collections;

    [Il2CppSetOption(Option.NullChecks, false)]
    [Il2CppSetOption(Option.ArrayBoundsChecks, false)]
    [Il2CppSetOption(Option.DivideByZeroChecks, false)]
    public sealed class Archetype : IDisposable {
        internal UnmanagedEntityArray entities;
        internal int length;
        internal int capacity;

        internal ArchetypeHash hash;

        internal IntHashSet components;
        internal int[]      componentIds;
        internal int        componentIdsLength;

        internal IntSlotMap filtersMap;
        internal Filter[]   filters;
        internal int[]      filterSlots;

        internal Archetype(ArchetypeHash hash) {
            this.hash = hash;

            this.entities = new UnmanagedEntityArray(16);
            this.length   = 0;
            this.capacity = this.entities.Length;

            this.components = new IntHashSet(15);
            this.componentIds = new int[16];
            this.componentIdsLength = 0;

            this.filtersMap  = new IntSlotMap(3);
            this.filters     = new Filter[this.filtersMap.capacity];
            this.filterSlots = new int[this.filtersMap.capacity];
        }

        public void Dispose() {
            this.hash = default;

            this.entities.Dispose();
            this.entities = default;
            this.length = 0;
            this.capacity = 0;

            this.components = null;
            this.componentIds = null;
            this.componentIdsLength = 0;

            this.filtersMap?.Dispose();
            this.filtersMap = null;
            this.filters = null;
            this.filterSlots = null;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public unsafe int AddEntity(Entity entity) {
            if (this.length == this.capacity) {
                this.GrowEntities();
            }

            this.entities.ptr[this.length] = entity;
            return this.length++;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public unsafe void RemoveEntityAtIndex(int index) {
            this.entities.ptr[index] = this.entities.ptr[--this.length];
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void SyncComponentIds() {
            var len = this.components.length;
            if (len > this.componentIds.Length) {
                this.GrowComponentIds(len);
            }
            this.components.CopyTo(this.componentIds);
            this.componentIdsLength = len;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void GrowComponentIds(int minLength) {
            var newLen = this.componentIds.Length;
            while (newLen < minLength) {
                newLen <<= 1;
            }
            this.componentIds = new int[newLen];
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool IsEmpty() {
            return this.length == 0;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal void GrowEntities() {
            this.capacity <<= 1;
            this.entities.Resize(this.capacity);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void AddFilter(Filter filter, int indexInFilter) {
            var slotIndex = this.filtersMap.TakeSlot(filter.id, out var resized);
            if (resized) {
                this.GrowFilters();
            }

            this.filters[slotIndex] = filter;
            this.filterSlots[slotIndex] = indexInFilter;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void SetFilterSlot(Filter filter, int indexInFilter) {
            this.filtersMap.TryGetIndex(filter.id, out var slotIndex);
            this.filterSlots[slotIndex] = indexInFilter;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void RemoveFilter(Filter filter) {
            if (this.filtersMap.Remove(filter.id, out var slotIndex)) {
                this.filters[slotIndex] = default;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void ClearFilters() {
            Array.Clear(this.filters, 0, this.filtersMap.lastIndex);
            this.filtersMap.Clear();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal void GrowFilters() {
            ArrayHelpers.Grow(ref this.filters, this.filtersMap.capacity);
            ArrayHelpers.Grow(ref this.filterSlots, this.filtersMap.capacity);
        }
    }
}
