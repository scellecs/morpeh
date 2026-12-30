namespace Scellecs.Morpeh.Collections {
    using System;
    using System.Runtime.CompilerServices;
    using System.Runtime.InteropServices;
    using Unity.IL2CPP.CompilerServices;

    [Il2CppSetOption(Option.NullChecks, false)]
    [Il2CppSetOption(Option.ArrayBoundsChecks, false)]
    [Il2CppSetOption(Option.DivideByZeroChecks, false)]
    internal unsafe struct UnmanagedEntityArray : IDisposable {
        internal Entity* ptr;
#if NET5_0_OR_GREATER
        internal Entity[] data;
#endif
        internal int length;

        internal Entity this[int index] {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => this.ptr[index];
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            set => this.ptr[index] = value;
        }

        internal int Length => this.length;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal UnmanagedEntityArray(int size) {
            this.length = size;
#if NET5_0_OR_GREATER
            if (size > 0) {
                var arr = GC.AllocateUninitializedArray<Entity>(size, pinned: true);
                this.data = arr;
                this.ptr = (Entity*)Unsafe.AsPointer(ref MemoryMarshal.GetArrayDataReference(arr));
            } else {
                this.data = default;
                this.ptr = null;
            }
#else
            this.ptr = size > 0 ? (Entity*)UnmanagedAllocator.AllocZeroed(size * sizeof(Entity)) : null;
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

            var newArr = GC.AllocateUninitializedArray<Entity>(newSize, pinned: true);
            var copyLen = this.length < newSize ? this.length : newSize;
            if (this.data != null && copyLen > 0) {
                Array.Copy(this.data, 0, newArr, 0, copyLen);
            }

            this.data = newArr;
            this.ptr = (Entity*)Unsafe.AsPointer(ref MemoryMarshal.GetArrayDataReference(newArr));
            this.length = newSize;
#else
            this.ptr = (Entity*)UnmanagedAllocator.ReallocZeroed((byte*)this.ptr, this.length * sizeof(Entity), newSize * sizeof(Entity));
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
                UnmanagedAllocator.ZeroMemory((byte*)this.ptr, this.length * sizeof(Entity));
            }
#endif
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void CopyTo(Entity[] destination, int destinationIndex, int count) {
            if (count <= 0) {
                return;
            }

#if NET5_0_OR_GREATER
            Array.Copy(this.data, 0, destination, destinationIndex, count);
#else
            fixed (Entity* dst = &destination[destinationIndex]) {
                Buffer.MemoryCopy(this.ptr, dst, count * sizeof(Entity), count * sizeof(Entity));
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
                UnmanagedAllocator.Free(this.ptr, this.length * sizeof(Entity));
                this.ptr = null;
                this.length = 0;
            }
#endif
        }
    }
}
