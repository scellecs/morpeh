#if !NET5_0_OR_GREATER
namespace Scellecs.Morpeh.Collections {
    using System;
    using System.Runtime.CompilerServices;
    using System.Runtime.InteropServices;
    using Unity.IL2CPP.CompilerServices;

    [Il2CppEagerStaticClassConstruction]
    [Il2CppSetOption(Option.NullChecks, false)]
    [Il2CppSetOption(Option.ArrayBoundsChecks, false)]
    [Il2CppSetOption(Option.DivideByZeroChecks, false)]
    internal static unsafe class UnmanagedAllocator {
        private const int MIN_BUCKET_SHIFT      = 6;
        private const int MAX_BUCKET_SHIFT      = 14;
        private const int BUCKET_COUNT          = MAX_BUCKET_SHIFT - MIN_BUCKET_SHIFT + 1;
        private const int MAX_POOLED_PER_BUCKET = 64;

        private static readonly object   syncRoot     = new object();
        private static readonly IntPtr[] bucketHeads  = new IntPtr[BUCKET_COUNT];
        private static readonly int[]    bucketCounts = new int[BUCKET_COUNT];

        internal static long activeBytes;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int GetBucketIndex(int byteSize, out int allocSize) {
            if (byteSize <= (1 << MIN_BUCKET_SHIFT)) {
                allocSize = 1 << MIN_BUCKET_SHIFT;
                return 0;
            }

            if (byteSize > (1 << MAX_BUCKET_SHIFT)) {
                allocSize = byteSize;
                return -1;
            }

            var shift = MIN_BUCKET_SHIFT + 1;
            var size = 1 << shift;

            while (size < byteSize) {
                size <<= 1;
                shift++;
            }

            allocSize = size;
            return shift - MIN_BUCKET_SHIFT;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static byte* Alloc(int byteSize) {
            if (byteSize <= 0) {
                return null;
            }

            var bucket = GetBucketIndex(byteSize, out var allocSize);
            if (bucket >= 0) {
                lock (syncRoot) {
                    activeBytes += allocSize;
                    var head = bucketHeads[bucket];
                    if (head != IntPtr.Zero) {
                        var ptr = (byte*)head;
                        bucketHeads[bucket] = *(IntPtr*)ptr;
                        bucketCounts[bucket]--;
                        return ptr;
                    }
                }

                return (byte*)Marshal.AllocHGlobal(allocSize);
            }

            lock (syncRoot) {
                activeBytes += allocSize;
            }

            return (byte*)Marshal.AllocHGlobal(allocSize);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static byte* AllocZeroed(int byteSize) {
            var ptr = Alloc(byteSize);
            if (ptr != null) {
                ZeroMemory(ptr, byteSize);
            }

            return ptr;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static byte* ReallocZeroed(byte* oldPtr, int oldBytes, int newBytes) {
            if (newBytes <= 0) {
                if (oldPtr != null) {
                    Free(oldPtr, oldBytes);
                }

                return null;
            }

            var newPtr = Alloc(newBytes);
            var copyBytes = oldBytes < newBytes ? oldBytes : newBytes;
            if (oldPtr != null && copyBytes > 0) {
                Buffer.MemoryCopy(oldPtr, newPtr, newBytes, copyBytes);
            }

            if (newBytes > copyBytes) {
                ZeroMemory(newPtr + copyBytes, newBytes - copyBytes);
            }

            if (oldPtr != null) {
                Free(oldPtr, oldBytes);
            }

            return newPtr;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Free(void* ptr, int byteSize) {
            if (ptr == null || byteSize <= 0) {
                return;
            }

            var bucket = GetBucketIndex(byteSize, out var allocSize);
            if (bucket >= 0) {
                lock (syncRoot) {
                    activeBytes -= allocSize;
                    if (bucketCounts[bucket] < MAX_POOLED_PER_BUCKET) {
                        *(IntPtr*)ptr = bucketHeads[bucket];
                        bucketHeads[bucket] = (IntPtr)ptr;
                        bucketCounts[bucket]++;
                        return;
                    }
                }

                Marshal.FreeHGlobal((IntPtr)ptr);
                return;
            }

            lock (syncRoot) {
                activeBytes -= allocSize;
            }

            Marshal.FreeHGlobal((IntPtr)ptr);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Trim() {
            lock (syncRoot) {
                for (var i = 0; i < BUCKET_COUNT; i++) {
                    var head = bucketHeads[i];
                    bucketHeads[i] = IntPtr.Zero;
                    bucketCounts[i] = 0;

                    while (head != IntPtr.Zero) {
                        var next = *(IntPtr*)head;
                        Marshal.FreeHGlobal(head);
                        head = next;
                    }
                }
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static void ZeroMemory(byte* ptr, int byteSize) {
            var ulongCount = byteSize >> 3;
            var u = (ulong*)ptr;

            for (var i = 0; i < ulongCount; i++) {
                u[i] = 0UL;
            }

            var rem = byteSize & 7;
            if (rem != 0) {
                var tail = ptr + (ulongCount << 3);

                for (var i = 0; i < rem; i++) {
                    tail[i] = 0;
                }
            }
        }
    }
}
#endif
