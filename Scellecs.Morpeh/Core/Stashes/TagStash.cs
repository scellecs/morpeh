#if UNITY_EDITOR
#define MORPEH_DEBUG
#endif
#if !MORPEH_DEBUG
#define MORPEH_DEBUG_DISABLED
#endif

namespace Scellecs.Morpeh {
    using System;
    using System.Runtime.CompilerServices;
    using System.Runtime.InteropServices;
#if NET5_0_OR_GREATER
    using System.Numerics;
#endif
    using Collections;
    using JetBrains.Annotations;
    using Unity.IL2CPP.CompilerServices;

    [Il2CppEagerStaticClassConstruction]
    [Il2CppSetOption(Option.NullChecks, false)]
    [Il2CppSetOption(Option.ArrayBoundsChecks, false)]
    [Il2CppSetOption(Option.DivideByZeroChecks, false)]
    public unsafe sealed class TagStash : IStash {
        private const int PAGE_SHIFT     = 10;
        private const int PAGE_WORDS     = 1 << (PAGE_SHIFT - 6);
        private const int PAGE_WORD_MASK = PAGE_WORDS - 1;
        private const int PAGE_BYTES     = PAGE_WORDS * sizeof(ulong);

#if NET5_0_OR_GREATER
        private static readonly ulong[] emptyPageArray;
#else
        private static readonly byte[] deBruijn64 = {
            0, 1, 2, 53, 3, 7, 54, 27, 4, 38, 41, 8, 34, 55, 48, 28,
            62, 5, 39, 46, 44, 42, 22, 9, 24, 35, 59, 56, 49, 18, 29, 11,
            63, 52, 6, 26, 37, 40, 33, 47, 61, 45, 43, 21, 23, 58, 17, 10,
            51, 25, 36, 32, 60, 20, 57, 16, 50, 31, 19, 15, 30, 14, 13, 12
        };
#endif
        private static readonly ulong* emptyPage;

        static TagStash() {
#if NET5_0_OR_GREATER
            emptyPageArray = GC.AllocateArray<ulong>(PAGE_WORDS, pinned: true);
            emptyPage = (ulong*)Unsafe.AsPointer(ref MemoryMarshal.GetArrayDataReference(emptyPageArray));
#else
            var page = (ulong*)Marshal.AllocHGlobal(PAGE_BYTES);
            UnmanagedAllocator.ZeroMemory((byte*)page, PAGE_BYTES);
            emptyPage = page;
#endif
        }

        private ulong** pages;
        private int     pagesLength;
        private int     length;
#if NET5_0_OR_GREATER
        private IntPtr[] pagesStorage;
        private ulong[][] pageArrays;
#else
        private uint     entityIdLimit;
        private uint     worldTag;
        private ushort[] entitiesGens;
#endif
        internal World    world;
        private  Type     type;
        private  TypeInfo typeInfo;

        private IComponent lazyBoxedValue;

        [PublicAPI]
        public bool IsDisposed;

        [PublicAPI]
        public Type Type {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => this.type;
        }

        [PublicAPI]
        public int Length {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => this.length;
        }

        [UnityEngine.Scripting.Preserve]
        internal TagStash(World world, Type type, TypeInfo typeInfo, int capacity = -1) {
            this.world = world;
            this.type = type;
            this.typeInfo = typeInfo;
#if !NET5_0_OR_GREATER
            this.entitiesGens = world.entitiesGens;
            this.entityIdLimit = world.entityIdLimit;
            this.worldTag = world.worldTag;
#endif
            this.length = 0;

            this.pagesLength = 1;
#if NET5_0_OR_GREATER
            this.pagesStorage = GC.AllocateUninitializedArray<IntPtr>(1, pinned: true);
            this.pageArrays = new ulong[1][];
            this.pages = (ulong**)Unsafe.AsPointer(ref MemoryMarshal.GetArrayDataReference(this.pagesStorage));
#else
            this.pages = (ulong**)UnmanagedAllocator.Alloc(sizeof(ulong*));
#endif
            this.pages[0] = emptyPage;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private bool IsEntityDisposed(Entity entity) {
#if NET5_0_OR_GREATER
            return this.world.IsDisposed(entity);
#else
            var id = entity.Id;
            if ((uint)(id - 1) >= this.entityIdLimit) {
                return true;
            }

            var gen = this.entitiesGens[id];
            return (uint)((ulong)entity.value >> 32) != (((uint)gen << 16) | this.worldTag);
#endif
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        void IStash.UpdateEntitiesMeta(ushort[] entitiesGens, uint entityIdLimit) {
#if !NET5_0_OR_GREATER
            this.entitiesGens = entitiesGens;
            this.entityIdLimit = entityIdLimit;
#endif
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private ulong* AllocPage(uint pageIndex) {
#if NET5_0_OR_GREATER
            var arr = GC.AllocateArray<ulong>(PAGE_WORDS, pinned: true);
            this.pageArrays[pageIndex] = arr;
            var page = (ulong*)Unsafe.AsPointer(ref MemoryMarshal.GetArrayDataReference(arr));
            this.pages[pageIndex] = page;
            return page;
#else
            var page = (ulong*)UnmanagedAllocator.AllocZeroed(PAGE_BYTES);
            this.pages[pageIndex] = page;
            return page;
#endif
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void GrowPages(uint pageIndex) {
            var newLength = this.pagesLength > 0 ? this.pagesLength : 1;

            while ((uint)newLength <= pageIndex) {
                newLength <<= 1;
            }

#if NET5_0_OR_GREATER
            var newPagesStorage = GC.AllocateUninitializedArray<IntPtr>(newLength, pinned: true);
            var newPageArrays = new ulong[newLength][];
            var newPages = (ulong**)Unsafe.AsPointer(ref MemoryMarshal.GetArrayDataReference(newPagesStorage));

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
            var newPages = (ulong**)UnmanagedAllocator.Alloc(newLength * sizeof(ulong*));

            for (var i = 0; i < this.pagesLength; i++) {
                newPages[i] = this.pages[i];
            }

            for (var i = this.pagesLength; i < newLength; i++) {
                newPages[i] = emptyPage;
            }

            if (this.pages != null) {
                UnmanagedAllocator.Free(this.pages, this.pagesLength * sizeof(ulong*));
            }

            this.pages = newPages;
            this.pagesLength = newLength;
#endif
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private bool SetBit(int key) {
            var pageIndex = (uint)key >> PAGE_SHIFT;
            if (pageIndex >= (uint)this.pagesLength) {
                this.GrowPages(pageIndex);
            }

            var page = this.pages[pageIndex];
            if (page == emptyPage) {
                page = this.AllocPage(pageIndex);
            }

            var wordIndex = (key >> 6) & PAGE_WORD_MASK;
            var mask = 1UL << (key & 63);
            var word = page[wordIndex];
            if ((word & mask) != 0UL) {
                return false;
            }

            page[wordIndex] = word | mask;
            ++this.length;
            return true;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private bool ClearBit(int key) {
            var pageIndex = (uint)key >> PAGE_SHIFT;
            if (pageIndex >= (uint)this.pagesLength) {
                return false;
            }

            var page = this.pages[pageIndex];
            var wordIndex = (key >> 6) & PAGE_WORD_MASK;
            var mask = 1UL << (key & 63);
            var word = page[wordIndex];
            if ((word & mask) == 0UL) {
                return false;
            }

            page[wordIndex] = word & ~mask;
            --this.length;
            return true;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private bool HasBit(int key) {
            var pageIndex = (uint)key >> PAGE_SHIFT;
            return pageIndex < (uint)this.pagesLength &&
                   (this.pages[pageIndex][(key >> 6) & PAGE_WORD_MASK] & (1UL << (key & 63))) != 0UL;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Add(Entity entity) {
            this.world.ThreadSafetyCheck();

            if (this.IsEntityDisposed(entity)) {
                InvalidAddOperationException.ThrowDisposedEntity(entity, this.type);
            }

            if (this.SetBit(entity.Id)) {
                this.world.TransientChangeAddComponent(entity.Id, ref this.typeInfo);
            } else {
                InvalidAddOperationException.ThrowAlreadyExists(entity, this.type);
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Set(Entity entity) {
            this.world.ThreadSafetyCheck();

            if (this.IsEntityDisposed(entity)) {
                InvalidSetOperationException.ThrowDisposedEntity(entity, this.type);
            }

            if (this.SetBit(entity.Id)) {
                this.world.TransientChangeAddComponent(entity.Id, ref this.typeInfo);
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Remove(Entity entity) {
            this.world.ThreadSafetyCheck();

            if (this.IsEntityDisposed(entity)) {
                InvalidRemoveOperationException.ThrowDisposedEntity(entity, this.type);
            }

            if (!this.ClearBit(entity.Id)) {
                return false;
            }

            this.world.TransientChangeRemoveComponent(entity.Id, ref this.typeInfo);
            return true;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void RemoveAll() {
            this.world.ThreadSafetyCheck();

            if (this.length == 0) {
                return;
            }

            var pages = this.pages;
            var pagesLength = this.pagesLength;
            var empty = emptyPage;
            var world = this.world;
#if !NET5_0_OR_GREATER
            var table = deBruijn64;
#endif

            for (var p = 0; p < pagesLength; p++) {
                var page = pages[p];
                if (page == empty) {
                    continue;
                }

                var pageBase = p << PAGE_SHIFT;

                for (var w = 0; w < PAGE_WORDS; w++) {
                    var word = page[w];
                    if (word == 0UL) {
                        continue;
                    }

                    page[w] = 0UL;
                    var wordBase = pageBase + (w << 6);

                    while (word != 0UL) {
#if NET5_0_OR_GREATER
                        var bit = BitOperations.TrailingZeroCount(word);
#else
                        var lsb = word & (ulong)(-(long)word);
                        var bit = (int)table[(lsb * 0x022fdd63cc95386dUL) >> 58];
#endif
                        world.TransientChangeRemoveComponent(wordBase + bit, ref this.typeInfo);
                        word &= word - 1UL;
                    }
                }
            }

            this.length = 0;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        void IStash.Clean(Entity entity) {
            this.ClearBit(entity.Id);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Migrate(Entity from, Entity to, bool overwrite = true) {
            this.world.ThreadSafetyCheck();

            if (this.IsEntityDisposed(from)) {
                InvalidMigrateOperationException.ThrowDisposedEntityFrom(from, this.type);
            }

            if (this.IsEntityDisposed(to)) {
                InvalidMigrateOperationException.ThrowDisposedEntityTo(to, this.type);
            }

            if (!this.HasBit(from.Id)) {
                return;
            }

            if (this.SetBit(to.Id)) {
                this.world.TransientChangeAddComponent(to.Id, ref this.typeInfo);
            }

            if (this.ClearBit(from.Id)) {
                this.world.TransientChangeRemoveComponent(from.Id, ref this.typeInfo);
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Has(Entity entity) {
            this.world.ThreadSafetyCheck();

            if (this.IsEntityDisposed(entity)) {
                InvalidHasOperationException.ThrowDisposedEntity(entity, this.type);
            }

            return this.HasBit(entity.Id);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool IsEmpty() {
            this.world.ThreadSafetyCheck();

            return this.length == 0;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool IsNotEmpty() {
            this.world.ThreadSafetyCheck();

            return this.length != 0;
        }

        public IComponent GetBoxed(Entity entity) {
            this.world.ThreadSafetyCheck();

            if (this.IsEntityDisposed(entity)) {
                InvalidGetOperationException.ThrowDisposedEntity(entity, this.type);
            }

            if (this.HasBit(entity.Id)) {
                return this.lazyBoxedValue ??= (IComponent)Activator.CreateInstance(this.type);
            }

            InvalidGetOperationException.ThrowMissing(entity, this.type);
            return default;
        }

        public IComponent GetBoxed(Entity entity, out bool exists) {
            this.world.ThreadSafetyCheck();

            if (this.IsEntityDisposed(entity)) {
                InvalidGetOperationException.ThrowDisposedEntity(entity, this.type);
            }

            exists = this.HasBit(entity.Id);

            if (!exists) {
                return default;
            }

            return this.lazyBoxedValue ??= (IComponent)Activator.CreateInstance(this.type);
        }

        public void SetBoxed(Entity entity, IComponent value) {
            this.world.ThreadSafetyCheck();

            if (this.IsEntityDisposed(entity)) {
                InvalidSetOperationException.ThrowDisposedEntity(entity, this.type);
            }

            if (this.SetBit(entity.Id)) {
                this.world.TransientChangeAddComponent(entity.Id, ref this.typeInfo);
            }
        }

        public void Dispose() {
            if (this.IsDisposed) {
                return;
            }

            this.world.ThreadSafetyCheck();

#if NET5_0_OR_GREATER
            this.pagesStorage = default;
            this.pageArrays = default;
            this.pages = null;
            this.pagesLength = 0;
#else
            var pages = this.pages;
            if (pages != null) {
                var pagesLength = this.pagesLength;
                var empty = emptyPage;
                for (var i = 0; i < pagesLength; i++) {
                    var page = pages[i];
                    if (page != null && page != empty) {
                        UnmanagedAllocator.Free(page, PAGE_BYTES);
                    }
                }

                UnmanagedAllocator.Free(pages, pagesLength * sizeof(ulong*));
                this.pages = null;
                this.pagesLength = 0;
            }
#endif

            this.length = 0;
            this.world = default;
            this.typeInfo = default;
#if !NET5_0_OR_GREATER
            this.entitiesGens = default;
            this.entityIdLimit = 0;
#endif

            this.IsDisposed = true;
        }
    }
}
