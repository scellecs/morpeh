namespace Scellecs.Morpeh {
    using System;
    using System.Runtime.CompilerServices;
    using Collections;
    using Unity.IL2CPP.CompilerServices;

    [Il2CppSetOption(Option.NullChecks, false)]
    [Il2CppSetOption(Option.ArrayBoundsChecks, false)]
    [Il2CppSetOption(Option.DivideByZeroChecks, false)]
    internal sealed class DirtyComponentBuffer {
        internal const int INLINE_SHIFT = 2;
        internal const int INLINE_CAP   = 1 << INLINE_SHIFT;

        internal int     count;
        internal int     capacity;
        internal int[]   addedCounts;
        internal int[]   removedCounts;
        internal int[]   addedInline;
        internal int[]   removedInline;
        internal int[][] addedOverflow;
        internal int[][] removedOverflow;
        internal bool    hasOverflow;

        internal DirtyComponentBuffer(int initialCapacity = 32) {
            this.count = 0;
            this.capacity = initialCapacity;
            this.addedCounts = new int[initialCapacity];
            this.removedCounts = new int[initialCapacity];
            this.addedInline = default;
            this.removedInline = default;
            this.addedOverflow = default;
            this.removedOverflow = default;
            this.hasOverflow = false;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal int AllocateSlot() {
            var slot = this.count++;
            if (slot == this.capacity) {
                this.GrowSlots();
            }

            this.addedCounts[slot] = 0;
            this.removedCounts[slot] = 0;
            return slot;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void GrowSlots() {
            var newCapacity = this.capacity << 1;
            ArrayHelpers.Grow(ref this.addedCounts, newCapacity);
            ArrayHelpers.Grow(ref this.removedCounts, newCapacity);
            if (this.addedInline != null) {
                ArrayHelpers.Grow(ref this.addedInline, newCapacity << INLINE_SHIFT);
            }

            if (this.removedInline != null) {
                ArrayHelpers.Grow(ref this.removedInline, newCapacity << INLINE_SHIFT);
            }

            if (this.addedOverflow != null) {
                ArrayHelpers.Grow(ref this.addedOverflow, newCapacity);
            }

            if (this.removedOverflow != null) {
                ArrayHelpers.Grow(ref this.removedOverflow, newCapacity);
            }

            this.capacity = newCapacity;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void EnsureAddedInline() {
            this.addedInline = new int[this.capacity << INLINE_SHIFT];
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void EnsureRemovedInline() {
            this.removedInline = new int[this.capacity << INLINE_SHIFT];
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal bool TryCancelRemoved(int slot, int typeId) {
            var remCount = this.removedCounts[slot];
            if (remCount == 0) {
                return false;
            }

            if (remCount <= INLINE_CAP) {
                var arr = this.removedInline;
                var baseIdx = slot << INLINE_SHIFT;

                for (var i = remCount - 1; i >= 0; i--) {
                    if (arr[baseIdx + i] != typeId) {
                        continue;
                    }

                    arr[baseIdx + i] = arr[baseIdx + --remCount];
                    this.removedCounts[slot] = remCount;
                    return true;
                }

                return false;
            }

            return this.TryCancelRemovedOverflow(slot, typeId, remCount);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private bool TryCancelRemovedOverflow(int slot, int typeId, int remCount) {
            var arr = this.removedOverflow[slot];

            for (var i = remCount - 1; i >= 0; i--) {
                if (arr[i] != typeId) {
                    continue;
                }

                arr[i] = arr[--remCount];
                this.removedCounts[slot] = remCount;
                if (remCount == INLINE_CAP) {
                    var inlineArr = this.removedInline;
                    var baseIdx = slot << INLINE_SHIFT;

                    for (var j = 0; j < INLINE_CAP; j++) {
                        inlineArr[baseIdx + j] = arr[j];
                    }
                }

                return true;
            }

            return false;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal bool TryCancelAdded(int slot, int typeId) {
            var addCount = this.addedCounts[slot];
            if (addCount == 0) {
                return false;
            }

            if (addCount <= INLINE_CAP) {
                var arr = this.addedInline;
                var baseIdx = slot << INLINE_SHIFT;

                for (var i = addCount - 1; i >= 0; i--) {
                    if (arr[baseIdx + i] != typeId) {
                        continue;
                    }

                    arr[baseIdx + i] = arr[baseIdx + --addCount];
                    this.addedCounts[slot] = addCount;
                    return true;
                }

                return false;
            }

            return this.TryCancelAddedOverflow(slot, typeId, addCount);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private bool TryCancelAddedOverflow(int slot, int typeId, int addCount) {
            var arr = this.addedOverflow[slot];

            for (var i = addCount - 1; i >= 0; i--) {
                if (arr[i] != typeId) {
                    continue;
                }

                arr[i] = arr[--addCount];
                this.addedCounts[slot] = addCount;
                if (addCount == INLINE_CAP) {
                    var inlineArr = this.addedInline;
                    var baseIdx = slot << INLINE_SHIFT;

                    for (var j = 0; j < INLINE_CAP; j++) {
                        inlineArr[baseIdx + j] = arr[j];
                    }
                }

                return true;
            }

            return false;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void AddComponent(int slot, int typeId) {
            var addCount = this.addedCounts[slot];
            if (addCount < INLINE_CAP) {
                if (this.addedInline == null) {
                    this.EnsureAddedInline();
                }

                this.addedInline[(slot << INLINE_SHIFT) + addCount] = typeId;
                this.addedCounts[slot] = addCount + 1;
                return;
            }

            this.AddComponentOverflow(slot, typeId, addCount);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void AddComponentOverflow(int slot, int typeId, int addCount) {
            if (this.addedOverflow == null) {
                this.addedOverflow = new int[this.capacity][];
            }

            this.hasOverflow = true;
            var arr = this.addedOverflow[slot];
            if (arr == null) {
                arr = new int[INLINE_CAP << 1];
                var inlineArr = this.addedInline;
                var baseIdx = slot << INLINE_SHIFT;

                for (var i = 0; i < INLINE_CAP; i++) {
                    arr[i] = inlineArr[baseIdx + i];
                }

                this.addedOverflow[slot] = arr;
            } else if (addCount == INLINE_CAP) {
                var inlineArr = this.addedInline;
                var baseIdx = slot << INLINE_SHIFT;

                for (var i = 0; i < INLINE_CAP; i++) {
                    arr[i] = inlineArr[baseIdx + i];
                }
            } else if (addCount == arr.Length) {
                ArrayHelpers.Grow(ref arr, addCount << 1);
                this.addedOverflow[slot] = arr;
            }

            arr[addCount] = typeId;
            this.addedCounts[slot] = addCount + 1;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void RemoveComponent(int slot, int typeId) {
            var remCount = this.removedCounts[slot];
            if (remCount < INLINE_CAP) {
                if (this.removedInline == null) {
                    this.EnsureRemovedInline();
                }

                this.removedInline[(slot << INLINE_SHIFT) + remCount] = typeId;
                this.removedCounts[slot] = remCount + 1;
                return;
            }

            this.RemoveComponentOverflow(slot, typeId, remCount);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void RemoveComponentOverflow(int slot, int typeId, int remCount) {
            if (this.removedOverflow == null) {
                this.removedOverflow = new int[this.capacity][];
            }

            this.hasOverflow = true;
            var arr = this.removedOverflow[slot];
            if (arr == null) {
                arr = new int[INLINE_CAP << 1];
                var inlineArr = this.removedInline;
                var baseIdx = slot << INLINE_SHIFT;

                for (var i = 0; i < INLINE_CAP; i++) {
                    arr[i] = inlineArr[baseIdx + i];
                }

                this.removedOverflow[slot] = arr;
            } else if (remCount == INLINE_CAP) {
                var inlineArr = this.removedInline;
                var baseIdx = slot << INLINE_SHIFT;

                for (var i = 0; i < INLINE_CAP; i++) {
                    arr[i] = inlineArr[baseIdx + i];
                }
            } else if (remCount == arr.Length) {
                ArrayHelpers.Grow(ref arr, remCount << 1);
                this.removedOverflow[slot] = arr;
            }

            arr[remCount] = typeId;
            this.removedCounts[slot] = remCount + 1;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal int[] GetAddedBuffer(int slot, int addCount, out int offset) {
            if (addCount <= INLINE_CAP) {
                offset = slot << INLINE_SHIFT;
                return this.addedInline;
            }

            offset = 0;
            return this.addedOverflow[slot];
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal int[] GetRemovedBuffer(int slot, int remCount, out int offset) {
            if (remCount <= INLINE_CAP) {
                offset = slot << INLINE_SHIFT;
                return this.removedInline;
            }

            offset = 0;
            return this.removedOverflow[slot];
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void Reset() {
            this.count = 0;
        }
    }
}
