namespace Scellecs.Morpeh.Collections {
    using System;
    using System.Runtime.CompilerServices;
    using JetBrains.Annotations;
    using Unity.IL2CPP.CompilerServices;

    [Il2CppSetOption(Option.NullChecks, false)]
    [Il2CppSetOption(Option.ArrayBoundsChecks, false)]
    [Il2CppSetOption(Option.DivideByZeroChecks, false)]
    public static unsafe class LongHashMapExtensions {
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void Expand<T>(this LongHashMap<T> hashMap) {
            var newCapacityMinusOne = HashHelpers.GetCapacity(hashMap.length);
            var newCapacity         = newCapacityMinusOne + 1;

            ArrayHelpers.Grow(ref hashMap.slots, newCapacity);
            ArrayHelpers.Grow(ref hashMap.data, newCapacity);

            var newBuckets = new int[newCapacity];
            var slots = hashMap.slots;

            for (int i = 0, len = hashMap.lastIndex; i < len; ++i) {
                ref var slot = ref slots[i];

                var newResizeIndex = (slot.key - 1) & newCapacityMinusOne;
                slot.next = newBuckets[newResizeIndex] - 1;

                newBuckets[newResizeIndex] = i + 1;
            }

            hashMap.buckets = newBuckets;
            hashMap.capacity = newCapacity;
            hashMap.capacityMinusOne = newCapacityMinusOne;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool Add<T>(this LongHashMap<T> hashMap, long key, in T value, out int slotIndex) {
            var rem = key & hashMap.capacityMinusOne;
            var slots = hashMap.slots;

            for (var i = hashMap.buckets[rem] - 1; i >= 0; i = slots[i].next) {
                if (slots[i].key - 1 == key) {
                    slotIndex = -1;
                    return false;
                }
            }

            if (hashMap.freeIndex >= 0) {
                slotIndex = hashMap.freeIndex;
                hashMap.freeIndex = slots[slotIndex].next;
            }
            else {
                if (hashMap.lastIndex == hashMap.capacity) {
                    hashMap.Expand();
                    rem = key & hashMap.capacityMinusOne;
                    slots = hashMap.slots;
                }

                slotIndex = hashMap.lastIndex;
                ++hashMap.lastIndex;
            }

            ref var newSlot = ref slots[slotIndex];

            newSlot.key  = key + 1;
            newSlot.next = hashMap.buckets[rem] - 1;

            hashMap.data[slotIndex] = value;

            hashMap.buckets[rem] = slotIndex + 1;

            ++hashMap.length;
            return true;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool Set<T>(this LongHashMap<T> hashMap, long key, in T value, out int slotIndex) {
            var rem = key & hashMap.capacityMinusOne;
            var slots = hashMap.slots;

            for (var i = hashMap.buckets[rem] - 1; i >= 0; i = slots[i].next) {
                if (slots[i].key - 1 == key) {
                    hashMap.data[i] = value;
                    slotIndex       = i;
                    return false;
                }
            }

            if (hashMap.freeIndex >= 0) {
                slotIndex         = hashMap.freeIndex;
                hashMap.freeIndex = slots[slotIndex].next;
            }
            else {
                if (hashMap.lastIndex == hashMap.capacity) {
                    hashMap.Expand();
                    rem = key & hashMap.capacityMinusOne;
                    slots = hashMap.slots;
                }

                slotIndex = hashMap.lastIndex;
                ++hashMap.lastIndex;
            }

            ref var newSlot = ref slots[slotIndex];

            newSlot.key  = key + 1;
            newSlot.next = hashMap.buckets[rem] - 1;

            hashMap.data[slotIndex] = value;

            hashMap.buckets[rem] = slotIndex + 1;

            ++hashMap.length;
            return true;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool Remove<T>(this LongHashMap<T> hashMap, long key, [CanBeNull] out T lastValue) {
            var rem = key & hashMap.capacityMinusOne;
            var slots = hashMap.slots;

            int next;
            int num = -1;
            for (var i = hashMap.buckets[rem] - 1; i >= 0; i = next) {
                ref var slot = ref slots[i];
                if (slot.key - 1 == key) {
                    if (num < 0) {
                        hashMap.buckets[rem] = slot.next + 1;
                    }
                    else {
                        slots[num].next = slot.next;
                    }

                    lastValue       = hashMap.data[i];
                    hashMap.data[i] = default;

                    slot.key  = -1;
                    slot.next = hashMap.freeIndex;

                    --hashMap.length;
                    if (hashMap.length == 0) {
                        hashMap.lastIndex = 0;
                        hashMap.freeIndex = -1;
                    }
                    else {
                        hashMap.freeIndex = i;
                    }

                    return true;
                }

                next = slot.next;
                num  = i;
            }

            lastValue = default;
            return false;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool Has(this LongHashMap hashMap, long key) {
            var rem = key & hashMap.capacityMinusOne;
            var slots = hashMap.slots;

            int next;
            for (var i = hashMap.buckets[rem] - 1; i >= 0; i = next) {
                ref var slot = ref slots[i];
                if (slot.key - 1 == key) {
                    return true;
                }

                next = slot.next;
            }

            return false;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool TryGetValue<T>(this LongHashMap<T> hashMap, long key, [CanBeNull] out T value) {
            var index = hashMap.TryGetIndex(key);
            if (index >= 0) {
                value = hashMap.data[index];
                return true;
            }

            value = default;
            return false;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static T GetValueByKey<T>(this LongHashMap<T> hashMap, long key) {
            var index = hashMap.TryGetIndex(key);
            if (index >= 0) {
                return hashMap.data[index];
            }

            throw new ArgumentException(nameof(key));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ref T TryGetValueRefByKey<T>(this LongHashMap<T> hashMap, long key, out bool exist) {
            var index = hashMap.TryGetIndex(key);
            if (index >= 0) {
                exist = true;
                return ref hashMap.data[index];
            }

            exist = false;
            return ref hashMap.data[0];
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ref T GetValueRefByKey<T>(this LongHashMap<T> hashMap, long key) {
            var index = hashMap.TryGetIndex(key);
            if (index >= 0) {
                return ref hashMap.data[index];
            }

            throw new ArgumentException(nameof(key));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static T GetValueByIndex<T>(this LongHashMap<T> hashMap, int index) => hashMap.data[index];

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ref T GetValueRefByIndex<T>(this LongHashMap<T> hashMap, int index) => ref hashMap.data[index];

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long GetKeyByIndex(this LongHashMap hashMap, int index) => hashMap.slots[index].key - 1;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int TryGetIndex(this LongHashMap hashMap, long key) {
            var rem = key & hashMap.capacityMinusOne;
            var slots = hashMap.slots;

            int next;
            for (var i = hashMap.buckets[rem] - 1; i >= 0; i = next) {
                ref var slot = ref slots[i];
                if (slot.key - 1 == key) {
                    return i;
                }

                next = slot.next;
            }

            return -1;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void CopyTo<T>(this LongHashMap<T> hashMap, T[] array) {
            var slots = hashMap.slots;
            var data = hashMap.data;
            int num = 0;
            for (int i = 0, li = hashMap.lastIndex, len = hashMap.length; i < li && num < len; ++i) {
                if (slots[i].key - 1 < 0) {
                    continue;
                }

                array[num] = data[i];
                ++num;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void Clear<T>(this LongHashMap<T> hashMap) {
            if (hashMap.lastIndex <= 0) {
                return;
            }

            Array.Clear(hashMap.slots, 0, hashMap.lastIndex);
            Array.Clear(hashMap.buckets, 0, hashMap.capacity);
            Array.Clear(hashMap.data, 0, hashMap.capacity);

            hashMap.lastIndex = 0;
            hashMap.length    = 0;
            hashMap.freeIndex = -1;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static LongHashMap.Enumerator GetEnumerator(this LongHashMap hashMap) {
            LongHashMap.Enumerator e;
            e.slots     = hashMap.slots;
            e.lastIndex = hashMap.lastIndex;
            e.index     = 0;
            e.current   = default;

            return e;
        }
    }
}
