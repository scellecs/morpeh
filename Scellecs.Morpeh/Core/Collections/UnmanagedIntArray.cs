namespace Scellecs.Morpeh.Collections {
    using System;
    using System.Runtime.CompilerServices;
    using System.Runtime.InteropServices;
    using Unity.IL2CPP.CompilerServices;

    [Il2CppSetOption(Option.NullChecks, false)]
    [Il2CppSetOption(Option.ArrayBoundsChecks, false)]
    [Il2CppSetOption(Option.DivideByZeroChecks, false)]
    internal unsafe struct UnmanagedIntArray : IDisposable {
        internal int* ptr;
#if NET5_0_OR_GREATER
        internal int[] data;
#endif
        internal int length;

        internal int this[int index] {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => this.ptr[index];
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            set => this.ptr[index] = value;
        }

        internal int Length => this.length;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal UnmanagedIntArray(int size) {
            this.length = size;
#if NET5_0_OR_GREATER
            if (size > 0) {
                var arr = GC.AllocateArray<int>(size, pinned: true);
                this.data = arr;
                this.ptr = (int*)Unsafe.AsPointer(ref MemoryMarshal.GetArrayDataReference(arr));
            } else {
                this.data = default;
                this.ptr = null;
            }
#else
            this.ptr = size > 0 ? (int*)UnmanagedAllocator.AllocZeroed(size * sizeof(int)) : null;
#endif
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal void Resize(int newSize) {
#if NET5_0_OR_GREATER
            if (newSize <= 0) {
                this.ptr = null;
                this.data = default;
                this.length = 0;
                return;
            }

            var newArr = GC.AllocateArray<int>(newSize, pinned: true);
            var copyLen = this.length < newSize ? this.length : newSize;
            if (this.data != null && copyLen > 0) {
                Array.Copy(this.data, 0, newArr, 0, copyLen);
            }

            this.data = newArr;
            this.ptr = (int*)Unsafe.AsPointer(ref MemoryMarshal.GetArrayDataReference(newArr));
            this.length = newSize;
#else
            this.ptr = (int*)UnmanagedAllocator.ReallocZeroed((byte*)this.ptr, this.length * sizeof(int), newSize * sizeof(int));
            this.length = newSize;
#endif
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void Clear() {
#if NET5_0_OR_GREATER
            if (this.data != null && this.length > 0) {
                Array.Clear(this.data, 0, this.length);
            }
#else
            if (this.ptr != null && this.length > 0) {
                UnmanagedAllocator.ZeroMemory((byte*)this.ptr, this.length * sizeof(int));
            }
#endif
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Dispose() {
#if NET5_0_OR_GREATER
            this.ptr = null;
            this.data = default;
            this.length = 0;
#else
            if (this.ptr != null) {
                UnmanagedAllocator.Free(this.ptr, this.length * sizeof(int));
                this.ptr = null;
                this.length = 0;
            }
#endif
        }
    }
}
