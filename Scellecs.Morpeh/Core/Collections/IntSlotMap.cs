namespace Scellecs.Morpeh {
    using System;
    using System.Runtime.CompilerServices;
    using System.Runtime.InteropServices;
    using Scellecs.Morpeh.Collections;
    using Unity.IL2CPP.CompilerServices;

    [Il2CppEagerStaticClassConstruction]
    [Il2CppSetOption(Option.NullChecks, false)]
    [Il2CppSetOption(Option.ArrayBoundsChecks, false)]
    [Il2CppSetOption(Option.DivideByZeroChecks, false)]
    internal unsafe sealed class IntSlotMap : IDisposable {
        internal const int PAGE_SHIFT = 8;
        internal const int PAGE_SIZE  = 1 << PAGE_SHIFT;
        internal const int PAGE_MASK  = PAGE_SIZE - 1;

#if NET5_0_OR_GREATER
        private static readonly int[] emptyPageArray;
#endif
        internal static readonly int* emptyPage;

        static IntSlotMap() {
#if NET5_0_OR_GREATER
            emptyPageArray = GC.AllocateArray<int>(PAGE_SIZE, pinned: true);
            emptyPage = (int*)Unsafe.AsPointer(ref MemoryMarshal.GetArrayDataReference(emptyPageArray));
#else
            var page = (int*)Marshal.AllocHGlobal(PAGE_SIZE * sizeof(int));
            UnmanagedAllocator.ZeroMemory((byte*)page, PAGE_SIZE * sizeof(int));
            emptyPage = page;
#endif
        }

        internal int               length;
        internal int               capacity;
        internal int               lastIndex;
        internal int               freeIndex;
        internal int**             pages;
        internal int               pagesLength;
#if NET5_0_OR_GREATER
        private IntPtr[]           pagesStorage;
        private int[][]            pageArrays;
#endif
        internal UnmanagedIntArray slots;

        public IntSlotMap(int capacity) {
            this.lastIndex = 0;
            this.length = 0;
            this.freeIndex = -1;

            this.capacity = HashHelpers.GetCapacity(capacity - 1) + 1;

            this.pagesLength = 1;
#if NET5_0_OR_GREATER
            this.pagesStorage = GC.AllocateUninitializedArray<IntPtr>(1, pinned: true);
            this.pageArrays = new int[1][];
            this.pages = (int**)Unsafe.AsPointer(ref MemoryMarshal.GetArrayDataReference(this.pagesStorage));
#else
            this.pages = (int**)UnmanagedAllocator.Alloc(sizeof(int*));
#endif
            this.pages[0] = emptyPage;

            this.slots = new UnmanagedIntArray(this.capacity);
        }

        public void Dispose() {
            this.lastIndex = 0;
            this.length = 0;
            this.freeIndex = -1;
            this.capacity = 0;

#if NET5_0_OR_GREATER
            this.pagesStorage = default;
            this.pageArrays = default;
            this.pages = null;
            this.pagesLength = 0;
#else
            if (this.pages != null) {
                for (var i = 0; i < this.pagesLength; i++) {
                    var page = this.pages[i];
                    if (page != null && page != emptyPage) {
                        UnmanagedAllocator.Free(page, PAGE_SIZE * sizeof(int));
                    }
                }

                UnmanagedAllocator.Free(this.pages, this.pagesLength * sizeof(int*));
                this.pages = null;
                this.pagesLength = 0;
            }
#endif

            this.slots.Dispose();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int GetKeyBySlotIndex(int slotIndex) {
            return this.slots.ptr[slotIndex] - 1;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Has(int key) {
            var pageIndex = (uint)key >> PAGE_SHIFT;
            return pageIndex < (uint)this.pagesLength && this.pages[pageIndex][key & PAGE_MASK] != 0;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Remove(int key, out int slotIndex) {
            var pageIndex = (uint)key >> PAGE_SHIFT;
            if (pageIndex < (uint)this.pagesLength) {
                ref var entry = ref this.pages[pageIndex][key & PAGE_MASK];
                if (entry != 0) {
                    slotIndex = entry - 1;
                    entry = 0;

                    this.slots.ptr[slotIndex] = -(this.freeIndex + 2);

                    --this.length;
                    if (this.length == 0) {
                        this.lastIndex = 0;
                        this.freeIndex = -1;
                    } else {
                        this.freeIndex = slotIndex;
                    }

                    return true;
                }
            }

            slotIndex = default;
            return false;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryGetIndex(int key, out int slotIndex) {
            var pageIndex = (uint)key >> PAGE_SHIFT;
            if (pageIndex < (uint)this.pagesLength) {
                slotIndex = this.pages[pageIndex][key & PAGE_MASK] - 1;
                if (slotIndex >= 0) {
                    return true;
                }
            }

            slotIndex = default;
            return false;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool IsKeySet(int key, out int slotIndex) {
            var pageIndex = (uint)key >> PAGE_SHIFT;
            if (pageIndex < (uint)this.pagesLength) {
                slotIndex = this.pages[pageIndex][key & PAGE_MASK] - 1;
                return slotIndex >= 0;
            }

            slotIndex = -1;
            return false;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool IsEmpty() {
            return this.length == 0;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool IsCapacityFull() {
            return this.lastIndex == this.capacity;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int TakeSlot(int key, out bool resized) {
            resized = false;

            int slotIndex;
            if (this.freeIndex >= 0) {
                slotIndex = this.freeIndex;
                this.freeIndex = -this.slots.ptr[slotIndex] - 2;
            } else {
                if (this.IsCapacityFull()) {
                    this.Expand();
                    resized = true;
                }

                slotIndex = this.lastIndex;
                ++this.lastIndex;
            }

            var pageIndex = (uint)key >> PAGE_SHIFT;
            if (pageIndex >= (uint)this.pagesLength) {
                this.GrowPages(pageIndex);
            }

            var page = this.pages[pageIndex];
            if (page == emptyPage) {
                page = this.AllocPage(pageIndex);
            }

            page[key & PAGE_MASK] = slotIndex + 1;

            this.slots.ptr[slotIndex] = key + 1;

            ++this.length;

            return slotIndex;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int GetOrTakeSlot(int key, out bool exists, out bool resized) {
            resized = false;

            var pageIndex = (uint)key >> PAGE_SHIFT;
            var page = emptyPage;
            if (pageIndex < (uint)this.pagesLength) {
                page = this.pages[pageIndex];
                var existing = page[key & PAGE_MASK] - 1;
                if (existing >= 0) {
                    exists = true;
                    return existing;
                }
            }

            exists = false;

            int slotIndex;
            if (this.freeIndex >= 0) {
                slotIndex = this.freeIndex;
                this.freeIndex = -this.slots.ptr[slotIndex] - 2;
            } else {
                if (this.IsCapacityFull()) {
                    this.Expand();
                    resized = true;
                }

                slotIndex = this.lastIndex;
                ++this.lastIndex;
            }

            if (page == emptyPage) {
                if (pageIndex >= (uint)this.pagesLength) {
                    this.GrowPages(pageIndex);
                }

                page = this.AllocPage(pageIndex);
            }

            page[key & PAGE_MASK] = slotIndex + 1;

            this.slots.ptr[slotIndex] = key + 1;

            ++this.length;

            return slotIndex;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int Expand() {
            var newCapacity = HashHelpers.GetCapacity(this.length) + 1;

            this.slots.Resize(newCapacity);
            this.capacity = newCapacity;

            return newCapacity;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void GrowPages(uint pageIndex) {
            var newLength = this.pagesLength > 0 ? this.pagesLength : 1;

            while ((uint)newLength <= pageIndex) {
                newLength <<= 1;
            }

#if NET5_0_OR_GREATER
            var newPagesStorage = GC.AllocateUninitializedArray<IntPtr>(newLength, pinned: true);
            var newPageArrays = new int[newLength][];
            var newPages = (int**)Unsafe.AsPointer(ref MemoryMarshal.GetArrayDataReference(newPagesStorage));

            for (var i = 0; i < this.pagesLength; i++) {
                newPages[i] = this.pages[i];
                newPageArrays[i] = this.pageArrays[i];
            }

            for (var i = this.pagesLength; i < newLength; i++) {
                newPages[i] = emptyPage;
            }

            this.pagesStorage = newPagesStorage;
            this.pageArrays = newPageArrays;
            this.pages = newPages;
            this.pagesLength = newLength;
#else
            var newPages = (int**)UnmanagedAllocator.Alloc(newLength * sizeof(int*));

            for (var i = 0; i < this.pagesLength; i++) {
                newPages[i] = this.pages[i];
            }

            for (var i = this.pagesLength; i < newLength; i++) {
                newPages[i] = emptyPage;
            }

            if (this.pages != null) {
                UnmanagedAllocator.Free(this.pages, this.pagesLength * sizeof(int*));
            }

            this.pages = newPages;
            this.pagesLength = newLength;
#endif
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int* AllocPage(uint pageIndex) {
#if NET5_0_OR_GREATER
            var arr = GC.AllocateArray<int>(PAGE_SIZE, pinned: true);
            this.pageArrays[pageIndex] = arr;
            var page = (int*)Unsafe.AsPointer(ref MemoryMarshal.GetArrayDataReference(arr));
            this.pages[pageIndex] = page;
            return page;
#else
            var page = (int*)UnmanagedAllocator.AllocZeroed(PAGE_SIZE * sizeof(int));
            this.pages[pageIndex] = page;
            return page;
#endif
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Clear() {
            var lastIndex = this.lastIndex;
            var slotsPtr = this.slots.ptr;
            var pages = this.pages;
            for (var i = 0; i < lastIndex; i++) {
                var key = slotsPtr[i] - 1;
                if (key >= 0) {
                    pages[(uint)key >> PAGE_SHIFT][key & PAGE_MASK] = 0;
                }
            }

            this.slots.Clear();
            this.lastIndex = 0;
            this.length = 0;
            this.freeIndex = -1;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Enumerator GetEnumerator() {
            Enumerator e;
            e.slots = this.slots.ptr;
            e.lastIndex = this.lastIndex;
            e.index = 0;
            e.current = default;
            return e;
        }

        [Il2CppSetOption(Option.NullChecks, false)]
        [Il2CppSetOption(Option.ArrayBoundsChecks, false)]
        [Il2CppSetOption(Option.DivideByZeroChecks, false)]
        public struct Enumerator {
            public int* slots;
            public int lastIndex;

            public int index;
            public int current;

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
        }
    }
}
