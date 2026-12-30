namespace Scellecs.Morpeh {
    using System.Runtime.CompilerServices;
    using Unity.IL2CPP.CompilerServices;

    [Il2CppSetOption(Option.NullChecks, false)]
    [Il2CppSetOption(Option.ArrayBoundsChecks, false)]
    [Il2CppSetOption(Option.DivideByZeroChecks, false)]
    public struct EntityData {
        internal Archetype     currentArchetype;
        internal ArchetypeHash nextArchetypeHash;

        internal int indexInCurrentArchetype;
        internal int dirtySlot;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void Initialize() {
            this.currentArchetype        = null;
            this.nextArchetypeHash       = default;
            this.indexInCurrentArchetype = -1;
            this.dirtySlot               = 0;
        }
    }
}
