namespace Scellecs.Morpeh {
    using System.Runtime.CompilerServices;
    using Collections;
    using Unity.IL2CPP.CompilerServices;

    [Il2CppSetOption(Option.NullChecks, false)]
    [Il2CppSetOption(Option.ArrayBoundsChecks, false)]
    [Il2CppSetOption(Option.DivideByZeroChecks, false)]
    internal sealed class FilterLookupMap {
        internal int    length;
        internal int    capacity;
        internal int    capacityMinusOne;
        internal int    lastIndex;
        internal int    freeIndex;
        internal int[]  buckets;
        internal Slot[] slots;

        internal FilterLookupMap(int initialCapacity = 16) {
            this.lastIndex = 0;
            this.length = 0;
            this.freeIndex = -1;
            this.capacityMinusOne = HashHelpers.GetCapacity(initialCapacity - 1);
            this.capacity = this.capacityMinusOne + 1;
            this.buckets = new int[this.capacity];
            this.slots = new Slot[this.capacity];
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int HashBucket(long incHash, long excHash, int mask) {
            var h = incHash ^ (excHash * unchecked((long)0x9E3779B97F4A7C15UL));
            return (int)(h ^ (long)((ulong)h >> 32)) & mask;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal bool TryGet(long incHash, long excHash, out Filter filter) {
            var rem = HashBucket(incHash, excHash, this.capacityMinusOne);
            var slots = this.slots;

            for (var i = this.buckets[rem] - 1; i >= 0;) {
                ref var slot = ref slots[i];
                if (slot.includeHash == incHash && slot.excludeHash == excHash) {
                    filter = slot.filter;
                    return true;
                }

                i = slot.next;
            }

            filter = default;
            return false;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal void Add(long incHash, long excHash, Filter filter) {
            var rem = HashBucket(incHash, excHash, this.capacityMinusOne);
            int slotIndex;
            if (this.freeIndex >= 0) {
                slotIndex = this.freeIndex;
                this.freeIndex = this.slots[slotIndex].next;
            } else {
                if (this.lastIndex == this.capacity) {
                    this.Expand();
                    rem = HashBucket(incHash, excHash, this.capacityMinusOne);
                }

                slotIndex = this.lastIndex++;
            }

            ref var newSlot = ref this.slots[slotIndex];
            newSlot.includeHash = incHash;
            newSlot.excludeHash = excHash;
            newSlot.filter = filter;
            newSlot.next = this.buckets[rem] - 1;
            this.buckets[rem] = slotIndex + 1;
            ++this.length;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal void Remove(long incHash, long excHash) {
            var rem = HashBucket(incHash, excHash, this.capacityMinusOne);
            var buckets = this.buckets;
            var slots = this.slots;
            var prev = -1;

            for (var i = buckets[rem] - 1; i >= 0;) {
                ref var slot = ref slots[i];
                var next = slot.next;
                if (slot.includeHash == incHash && slot.excludeHash == excHash) {
                    if (prev < 0) {
                        buckets[rem] = next + 1;
                    } else {
                        slots[prev].next = next;
                    }

                    slot.filter = default;
                    slot.includeHash = -1;
                    slot.excludeHash = -1;
                    slot.next = this.freeIndex;
                    --this.length;
                    if (this.length == 0) {
                        this.lastIndex = 0;
                        this.freeIndex = -1;
                    } else {
                        this.freeIndex = i;
                    }

                    return;
                }

                prev = i;
                i = next;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void Expand() {
            var newCapacityMinusOne = HashHelpers.GetCapacity(this.length);
            var newCapacity = newCapacityMinusOne + 1;

            ArrayHelpers.Grow(ref this.slots, newCapacity);
            var newBuckets = new int[newCapacity];
            var slots = this.slots;

            for (int i = 0, len = this.lastIndex; i < len; ++i) {
                ref var slot = ref slots[i];
                if (slot.filter == null) {
                    continue;
                }

                var rem = HashBucket(slot.includeHash, slot.excludeHash, newCapacityMinusOne);
                slot.next = newBuckets[rem] - 1;
                newBuckets[rem] = i + 1;
            }

            this.buckets = newBuckets;
            this.capacity = newCapacity;
            this.capacityMinusOne = newCapacityMinusOne;
        }

        [Il2CppSetOption(Option.NullChecks, false)]
        [Il2CppSetOption(Option.ArrayBoundsChecks, false)]
        [Il2CppSetOption(Option.DivideByZeroChecks, false)]
        internal struct Slot {
            internal long   includeHash;
            internal long   excludeHash;
            internal Filter filter;
            internal int    next;
        }
    }
}
