namespace Scellecs.Morpeh {
    using System.Runtime.CompilerServices;
    using JetBrains.Annotations;
    using Unity.IL2CPP.CompilerServices;

    [Il2CppSetOption(Option.NullChecks, false)]
    [Il2CppSetOption(Option.ArrayBoundsChecks, false)]
    [Il2CppSetOption(Option.DivideByZeroChecks, false)]
    public static unsafe class UnmanagedDisposableStashExtensions {
        [PublicAPI]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static UnmanagedDisposableStash<T>.Enumerator GetEnumerator<T>(this UnmanagedDisposableStash<T> stash) where T : unmanaged, IUnmanagedDisposableComponent {
            UnmanagedDisposableStash<T>.Enumerator e;
            e.mapEnumerator = stash.map.GetEnumerator();
            e.data = stash.data.ptr;
            e.elementSize = stash.elementSize;

            return e;
        }
    }
}
