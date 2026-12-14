namespace Scellecs.Morpeh {
    using System.Runtime.CompilerServices;
    using JetBrains.Annotations;
    using Unity.IL2CPP.CompilerServices;

    [Il2CppSetOption(Option.NullChecks, false)]
    [Il2CppSetOption(Option.ArrayBoundsChecks, false)]
    [Il2CppSetOption(Option.DivideByZeroChecks, false)]
    public static class DisposableStashExtensions {
        [PublicAPI]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static DisposableStash<T>.Enumerator GetEnumerator<T>(this DisposableStash<T> stash) where T : struct, IDisposableComponent {
            DisposableStash<T>.Enumerator e;
            e.mapEnumerator = stash.map.GetEnumerator();
            e.data = stash.data;

            return e;
        }
    }
}
