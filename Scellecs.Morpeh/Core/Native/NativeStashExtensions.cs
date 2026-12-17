#if MORPEH_BURST
namespace Scellecs.Morpeh.Native {
    using System.Runtime.CompilerServices;
    using Unity.Burst.CompilerServices;
    using Unity.IL2CPP.CompilerServices;

    [Il2CppSetOption(Option.NullChecks, false)]
    [Il2CppSetOption(Option.ArrayBoundsChecks, false)]
    [Il2CppSetOption(Option.DivideByZeroChecks, false)]
    public static unsafe class NativeStashExtensions {        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static NativeStash<TNative> AsNative<TNative>(this UnmanagedStash<TNative> stash) where TNative : unmanaged, IUnmanagedDataComponent {
            return CreateNativeStash<TNative>(stash);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static NativeStash<TNative> AsNative<TNative>(this UnmanagedDisposableStash<TNative> stash) where TNative : unmanaged, IUnmanagedDisposableComponent {
            return CreateNativeStash<TNative>(stash);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static NativeStash<TNative> CreateNativeStash<TNative>(UnmanagedStash stash) where TNative : unmanaged, IUnmanagedComponent {
            var slotMap = stash.map;

            NativeStash<TNative> nativeStash;
            nativeStash.data = (TNative*)stash.data.ptr;
            nativeStash.empty = (TNative*)stash.empty.ptr;
            nativeStash.map.pages = slotMap.pages;
            nativeStash.map.pagesLength = slotMap.pagesLength;
            nativeStash.map.slots = slotMap.slots.ptr;
            nativeStash.world = stash.world.AsNative();

            return nativeStash;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool Has<TNative>(this NativeStash<TNative> nativeStash, Entity entity) where TNative : unmanaged, IUnmanagedComponent {
            return nativeStash.world.Has(in entity) && nativeStash.map.IndexOf(entity.Id) != -1;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ref TNative Get<TNative>(this ref NativeStash<TNative> nativeStash, Entity entity) where TNative : unmanaged, IUnmanagedComponent {
            var idx = nativeStash.map.IndexOf(entity.Id);
            if (Hint.Likely(idx >= 0)) {
                return ref nativeStash.data[idx];
            }

            return ref *nativeStash.empty;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ref TNative Get<TNative>(this ref NativeStash<TNative> nativeStash, Entity entity, out bool exists) where TNative : unmanaged, IUnmanagedComponent {
            var idx = nativeStash.map.IndexOf(entity.Id);
            exists = idx >= 0 && nativeStash.world.Has(entity);
            if (exists) {
                return ref nativeStash.data[idx];
            }

            return ref *nativeStash.empty;
        }
    }
}
#endif