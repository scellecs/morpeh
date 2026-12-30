namespace Scellecs.Morpeh {
    using System.Runtime.CompilerServices;
    using JetBrains.Annotations;
    using Unity.IL2CPP.CompilerServices;

    [Il2CppSetOption(Option.NullChecks, false)]
    [Il2CppSetOption(Option.ArrayBoundsChecks, false)]
    [Il2CppSetOption(Option.DivideByZeroChecks, false)]
    public static class StashExtensions {
        [PublicAPI]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Stash<T>.Enumerator GetEnumerator<T>(this Stash<T> stash) where T : struct, IComponent {
            Stash<T>.Enumerator e;
            e.mapEnumerator = stash.map.GetEnumerator();
            e.data = stash.data;

            return e;
        }
    }
}
