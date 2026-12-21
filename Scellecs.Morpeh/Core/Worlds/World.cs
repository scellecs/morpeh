#if UNITY_EDITOR
#define MORPEH_DEBUG
#endif
#if !MORPEH_DEBUG
#define MORPEH_DEBUG_DISABLED
#endif

namespace Scellecs.Morpeh {
    using System;
    using System.Collections.Generic;
    using System.Runtime.CompilerServices;
    using Collections;
    using JetBrains.Annotations;
    using Sirenix.OdinInspector;
    using Unity.IL2CPP.CompilerServices;

    [Il2CppSetOption(Option.NullChecks, false)]
    [Il2CppSetOption(Option.ArrayBoundsChecks, false)]
    [Il2CppSetOption(Option.DivideByZeroChecks, false)]
    public sealed partial class World : IDisposable {
        [CanBeNull, PublicAPI]
        public static World Default {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => defaultWorld;
        }

        [CanBeNull]
        internal static World defaultWorld;

        [NotNull, PublicAPI]
        internal static World[] worlds = new World[WorldConstants.MAX_WORLDS_COUNT];

        [NotNull, PublicAPI]
        internal static int[] worldsIndices = new int[WorldConstants.MAX_WORLDS_COUNT];

        [NotNull, PublicAPI]
        internal static byte[] worldsGens = new byte[WorldConstants.MAX_WORLDS_COUNT];

        [PublicAPI]
        public bool DoNotDisableSystemOnException;

        internal static int worldsCount = 0;

        internal int filterCount;

        [NotNull, PublicAPI]
        public FilterBuilder Filter {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => FilterBuilder.Create(this);
        }
        
        [PublicAPI]
        public bool IsDisposed;
#if MORPEH_BURST
        [PublicAPI]
        public Unity.Jobs.JobHandle JobHandle;
#endif
        internal FilterLookupMap filterLookupFlat;
        internal FilterBuilder.Context[] filterBuilderPool;
        internal int filterBuilderPoolLength;

        internal IntStack freeFilterIDs;

        [ShowInInspector]
        internal EntityData[] entities;
        
        [ShowInInspector]
        internal ushort[] entitiesGens;
        
        //real entities count
        [ShowInInspector]
        internal int entitiesCount;
        //count + unused slots
        [ShowInInspector]
        internal int entitiesLength;
        //all possible slots
        [ShowInInspector]
        internal int entitiesCapacity;

        internal IntSparseSet dirtyEntities;
        internal IntSparseSet disposedEntities;
        internal DirtyComponentBuffer dirtyBuffer;

        [ShowInInspector]
        internal IntStack freeEntityIDs;

        [ShowInInspector]
        internal IStash[] stashes;

        [ShowInInspector]
        internal ArchetypeStore archetypes;
        [ShowInInspector]
        internal int archetypesCount;
        
        internal ArchetypePool archetypePool;
        
        [ShowInInspector]
        internal Archetype[] emptyArchetypes;
        
        [ShowInInspector]
        internal int emptyArchetypesCount;

        internal UnmanagedByteArray[] retiredData;

        [ShowInInspector]
        internal int retiredDataCount;
        
        [ShowInInspector]
        internal int identifier;

        [ShowInInspector]
        internal int generation;

        internal uint worldTag;
        internal uint entityIdLimit;
        
        [ShowInInspector]
        internal int threadIdLock;
        
#if MORPEH_DEBUG
        [ShowInInspector]
        internal int iteratorLevel;
#endif
        [ShowInInspector]
        public Metrics metrics;
        internal Metrics newMetrics;
        
        internal ComponentsToFiltersRelation componentsFiltersWith;
        internal ComponentsToFiltersRelation componentsFiltersWithout;

        [PublicAPI]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static World Create() {
            if (worldsCount == WorldConstants.MAX_WORLDS_COUNT) {
#if MORPEH_DEBUG
                MLogger.LogError($"Can not create a world, as the number of worlds has reached the limit of {WorldConstants.MAX_WORLDS_COUNT}");
#endif
                return null;
            }

            return new World().Initialize();
        }

        private World() {
            this.threadIdLock = System.Threading.Thread.CurrentThread.ManagedThreadId;

            this.filterLookupFlat = new FilterLookupMap(16);
            this.filterBuilderPool = new FilterBuilder.Context[2];
            this.filterBuilderPool[0] = FilterBuilder.Context.CreateDefault();
            this.filterBuilderPoolLength = 1;
            this.freeFilterIDs = new IntStack();
        }

        [PublicAPI]
        public void Dispose() {
            if (this.IsDisposed) {
                return;
            }

            this.entities         = null;
            this.entitiesCount    = -1;
            this.entitiesLength   = -1;
            this.entitiesCapacity = -1;

            this.entitiesGens     = null;
            this.entityIdLimit    = 0;
            this.dirtyBuffer      = null;

            this.freeEntityIDs.Clear();
            this.freeEntityIDs = null;
            
            this.filterCount = 0;            
            this.filterLookupFlat = null;
            this.filterBuilderPool = null;
            this.filterBuilderPoolLength = 0;
            this.freeFilterIDs.Clear();

            foreach (var stash in this.stashes) {
#if MORPEH_DEBUG
                try {
#endif
                    stash?.Dispose();
#if MORPEH_DEBUG
                }
                catch (Exception e) {
                    MLogger.LogError($"Can not dispose stash with type id {stash.Type}");
                    MLogger.LogException(e);
                }
#endif
            }
            this.stashes = null;

            this.FreeRetiredData();
            this.retiredData = null;

            foreach (var archetype in this.archetypes) {
#if MORPEH_DEBUG
                try {
#endif
                    archetype.Dispose();
#if MORPEH_DEBUG
                }
                catch (Exception e) {
                    MLogger.LogError($"Cannot dispose archetype with hash {archetype.hash}");
                    MLogger.LogException(e);
                }
#endif
            }
            this.archetypes = null;
            
            this.emptyArchetypes      = null;
            this.emptyArchetypesCount = 0;
            
            this.archetypePool.Dispose();
            this.archetypePool = default;
            
            this.IsDisposed = true;

            this.ApplyRemoveWorld();
#if !NET5_0_OR_GREATER
            if (worldsCount == 0) {
                UnmanagedAllocator.Trim();
            }
#endif
        }

        internal static void DisposeAllWorlds() {
            for (int i = worldsCount - 1; i >= 0; i--) {
                var world = worlds[i];
                if (!world.IsNullOrDisposed()) {
                    world.Dispose();
                }
            }
        }

        internal static void CleanupStatic() {
            DisposeAllWorlds();
            worldsCount = 0;
            defaultWorld = null;
            Array.Clear(worldsGens, 0, WorldConstants.MAX_WORLDS_COUNT);
        }

        public struct Metrics {
            public int entities;
            public int archetypes;
            public int filters;
            public int commits;
            public int migrations;
            public int stashResizes;
        }
    }
}
