namespace Scellecs.Morpeh {
    using System;
    using System.Runtime.CompilerServices;
    using System.Threading;
    using Unity.IL2CPP.CompilerServices;

    [Il2CppEagerStaticClassConstruction]
    [Il2CppSetOption(Option.NullChecks, false)]
    [Il2CppSetOption(Option.ArrayBoundsChecks, false)]
    [Il2CppSetOption(Option.DivideByZeroChecks, false)]
    internal static class StashCache<T> where T : struct, IComponent {
        internal static Stash<T>[] byWorld = new Stash<T>[4];
        private static readonly object syncRoot = new object();

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Set(int worldId, Stash<T> stash) {
            if ((uint)worldId >= (uint)WorldConstants.MAX_WORLDS_COUNT) {
                return;
            }

            lock (syncRoot) {
                var arr = byWorld;
                if (worldId >= arr.Length) {
                    var newLen = arr.Length;

                    while (worldId >= newLen) {
                        newLen <<= 1;
                    }

                    var newArr = new Stash<T>[newLen];
                    Array.Copy(arr, 0, newArr, 0, arr.Length);
                    newArr[worldId] = stash;
                    Volatile.Write(ref byWorld, newArr);
                } else {
                    arr[worldId] = stash;
                }
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Clear(int worldId) {
            if ((uint)worldId >= (uint)WorldConstants.MAX_WORLDS_COUNT) {
                return;
            }

            lock (syncRoot) {
                var arr = byWorld;
                if (worldId < arr.Length) {
                    arr[worldId] = default;
                }
            }
        }
    }
}
