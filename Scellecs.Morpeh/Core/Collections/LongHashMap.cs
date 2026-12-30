namespace Scellecs.Morpeh.Collections {
    using System;
    using System.Runtime.CompilerServices;
    using Unity.IL2CPP.CompilerServices;

    [Il2CppSetOption(Option.NullChecks, false)]
    [Il2CppSetOption(Option.ArrayBoundsChecks, false)]
    [Il2CppSetOption(Option.DivideByZeroChecks, false)]
    public struct LongHashMapSlot {
        public long key;
        public int next;
    }

    [Il2CppSetOption(Option.NullChecks, false)]
    [Il2CppSetOption(Option.ArrayBoundsChecks, false)]
    [Il2CppSetOption(Option.DivideByZeroChecks, false)]
    public class LongHashMap {
        public int length;
        public int capacity;
        public int capacityMinusOne;
        public int lastIndex;
        public int freeIndex;

        public int[] buckets;
        public LongHashMapSlot[] slots;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal LongHashMap(int capacity) {
            this.lastIndex = 0;
            this.length    = 0;
            this.freeIndex = -1;

            this.capacityMinusOne = HashHelpers.GetCapacity(capacity - 1);
            this.capacity         = this.capacityMinusOne + 1;

            this.buckets = new int[this.capacity];
            this.slots   = new LongHashMapSlot[this.capacity];
        }

        [Il2CppSetOption(Option.NullChecks, false)]
        [Il2CppSetOption(Option.ArrayBoundsChecks, false)]
        [Il2CppSetOption(Option.DivideByZeroChecks, false)]
        public struct Enumerator {
            public LongHashMapSlot[] slots;
            public int lastIndex;
            public int index;
            public int current;

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public bool MoveNext() {
                var slots = this.slots;
                var lastIndex = this.lastIndex;
                for (var idx = this.index; idx < lastIndex; ++idx) {
                    if (slots[idx].key - 1 < 0) {
                        continue;
                    }

                    this.current = idx;
                    this.index   = idx + 1;

                    return true;
                }

                this.index   = lastIndex + 1;
                this.current = default;
                return false;
            }

            public int Current {
                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                get => this.current;
            }
        }
    }

    [Il2CppSetOption(Option.NullChecks, false)]
    [Il2CppSetOption(Option.ArrayBoundsChecks, false)]
    [Il2CppSetOption(Option.DivideByZeroChecks, false)]
    /// <summary>
    /// Similar to Dictionary<long, T></long>. Fully supports only positive range of keys.
    /// </summary>
    public sealed class LongHashMap<T> : LongHashMap {
        public T[] data;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public LongHashMap(int capacity = 0) : base(capacity) {
            this.data = new T[this.capacity];
        }
    }
}
