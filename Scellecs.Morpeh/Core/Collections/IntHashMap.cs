namespace Scellecs.Morpeh.Collections {
    using System;
    using System.Runtime.CompilerServices;
    using Unity.IL2CPP.CompilerServices;

    [Serializable]
    [Il2CppSetOption(Option.NullChecks, false)]
    [Il2CppSetOption(Option.ArrayBoundsChecks, false)]
    [Il2CppSetOption(Option.DivideByZeroChecks, false)]
    public struct IntHashMapSlot {
        public int key;
        public int next;
    }

    [Il2CppSetOption(Option.NullChecks, false)]
    [Il2CppSetOption(Option.ArrayBoundsChecks, false)]
    [Il2CppSetOption(Option.DivideByZeroChecks, false)]
    public class IntHashMap {
        public int length;
        public int capacity;
        public int capacityMinusOne;
        public int lastIndex;
        public int freeIndex;

        public int[] buckets;
        public IntHashMapSlot[] slots;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal IntHashMap(int capacity) {
            this.lastIndex = 0;
            this.length    = 0;
            this.freeIndex = -1;

            this.capacityMinusOne = HashHelpers.GetCapacity(capacity - 1);
            this.capacity         = this.capacityMinusOne + 1;

            this.buckets = new int[this.capacity];
            this.slots   = new IntHashMapSlot[this.capacity];
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal IntHashMap(IntHashMap other) {
            this.lastIndex = other.lastIndex;
            this.length    = other.length;
            this.freeIndex = other.freeIndex;

            this.capacityMinusOne = other.capacityMinusOne;
            this.capacity         = other.capacity;

            this.buckets = new int[this.capacity];
            this.slots   = new IntHashMapSlot[this.capacity];

            Array.Copy(other.buckets, 0, this.buckets, 0, this.capacity);
            Array.Copy(other.slots, 0, this.slots, 0, this.capacity);
        }

        [Il2CppSetOption(Option.NullChecks, false)]
        [Il2CppSetOption(Option.ArrayBoundsChecks, false)]
        [Il2CppSetOption(Option.DivideByZeroChecks, false)]
        public struct Enumerator {
            public IntHashMapSlot[] slots;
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
    /// Similar to Dictionary<int, T></int>. Fully supports only positive range of keys.
    /// </summary>
    public sealed class IntHashMap<T> : IntHashMap {
        public T[] data;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IntHashMap(int capacity = 0) : base(capacity) {
            this.data = new T[this.capacity];
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IntHashMap(IntHashMap<T> other) : base(other) {
            this.data = new T[this.capacity];
            Array.Copy(other.data, 0, this.data, 0, this.capacity);
        }
    }
}
