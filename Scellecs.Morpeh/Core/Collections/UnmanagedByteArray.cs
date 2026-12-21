namespace Scellecs.Morpeh.Collections {
    using System;
    using System.Runtime.CompilerServices;
    using System.Runtime.InteropServices;
    using Unity.IL2CPP.CompilerServices;

    [Il2CppSetOption(Option.NullChecks, false)]
    [Il2CppSetOption(Option.ArrayBoundsChecks, false)]
    [Il2CppSetOption(Option.DivideByZeroChecks, false)]
    internal unsafe struct UnmanagedByteArray : IDisposable {
        internal byte* ptr;
#if NET5_0_OR_GREATER
        internal byte[] data;
#endif
        internal int length;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal UnmanagedByteArray(int size) {
            this.length = size;
#if NET5_0_OR_GREATER
            var arr = GC.AllocateArray<byte>(size, pinned: true);
            this.data = arr;
            this.ptr = (byte*)Unsafe.AsPointer(ref MemoryMarshal.GetArrayDataReference(arr));
#else
            this.ptr = UnmanagedAllocator.AllocZeroed(size);
#endif
        }

        // Returns a new block with this block's bytes and zeroes after them. This block is not freed.
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal UnmanagedByteArray CopyResized(int newSize) {
            var copyBytes = this.length < newSize ? this.length : newSize;
            var result = new UnmanagedByteArray();
            result.length = newSize;
#if NET5_0_OR_GREATER
            var newArr = GC.AllocateArray<byte>(newSize, pinned: true);
            Array.Copy(this.data, 0, newArr, 0, copyBytes);
            result.data = newArr;
            result.ptr = (byte*)Unsafe.AsPointer(ref MemoryMarshal.GetArrayDataReference(newArr));
#else
            result.ptr = UnmanagedAllocator.Alloc(newSize);
            if (copyBytes > 0) {
                Buffer.MemoryCopy(this.ptr, result.ptr, newSize, copyBytes);
            }

            if (newSize > copyBytes) {
                UnmanagedAllocator.ZeroMemory(result.ptr + copyBytes, newSize - copyBytes);
            }
#endif
            return result;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void Clear(int size) {
#if NET5_0_OR_GREATER
            Array.Clear(this.data, 0, size);
#else
            UnmanagedAllocator.ZeroMemory(this.ptr, size);
#endif
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Dispose() {
#if NET5_0_OR_GREATER
            this.data = default;
#else
            UnmanagedAllocator.Free(this.ptr, this.length);
#endif
            this.ptr = null;
            this.length = 0;
        }
    }
}
