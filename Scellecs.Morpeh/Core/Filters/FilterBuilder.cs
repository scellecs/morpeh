namespace Scellecs.Morpeh {
    using System;
    using System.Runtime.CompilerServices;
    using Scellecs.Morpeh.Collections;
    using Unity.IL2CPP.CompilerServices;

    [Il2CppSetOption(Option.NullChecks, false)]
    [Il2CppSetOption(Option.ArrayBoundsChecks, false)]
    [Il2CppSetOption(Option.DivideByZeroChecks, false)]
    public struct FilterBuilder {
        internal World    world;
        internal TypeHash includeHash;
        internal TypeHash excludeHash;
        internal Context  context;
        internal int      contextVersion;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static Context RentContext(World world) {
            var poolLength = world.filterBuilderPoolLength;
            if (poolLength == 0) {
                return Context.CreateDefault();
            }
            var nextLen = poolLength - 1;
            world.filterBuilderPoolLength = nextLen;
            var ctx = world.filterBuilderPool[nextLen];
            world.filterBuilderPool[nextLen] = null;
            return ctx;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static void ReturnContext(World world, Context ctx) {
            var pool = world.filterBuilderPool;
            var poolLength = world.filterBuilderPoolLength;
            if (poolLength == pool.Length) {
                GrowContextPool(world);
                pool = world.filterBuilderPool;
            }
            pool[poolLength] = ctx;
            world.filterBuilderPoolLength = poolLength + 1;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void GrowContextPool(World world) {
            Array.Resize(ref world.filterBuilderPool, world.filterBuilderPool.Length << 1);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static FilterBuilder Create(World world) {
            var ctx = RentContext(world);

            FilterBuilder fb;
            fb.world          = world;
            fb.includeHash    = default;
            fb.excludeHash    = default;
            fb.context        = ctx;
            fb.contextVersion = ctx.version;
            return fb;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public FilterBuilder With<T>() where T : struct, IComponent {
            var ctx = this.context;
            if (this.contextVersion != ctx.version) {
                FilterBuilderReuseException.Throw();
            }

            var typeId = ComponentId<T>.id;
            var withCount = ctx.withCount;
            var withArr = ctx.with;
            for (var i = withCount - 1; i >= 0; i--) {
                if (withArr[i] == typeId) {
                    ComponentExistsInFilterException.Throw(typeof(T));
                }
            }

            var withoutCount = ctx.withoutCount;
            if (withoutCount > 0) {
                var withoutArr = ctx.without;
                for (var i = withoutCount - 1; i >= 0; i--) {
                    if (withoutArr[i] == typeId) {
                        ComponentExistsInFilterException.Throw(typeof(T));
                    }
                }
            }

            if (withCount == withArr.Length) {
                GrowWith(ctx);
                withArr = ctx.with;
            }

            withArr[withCount] = typeId;
            ctx.withCount = withCount + 1;
            var nextVersion = unchecked(ctx.version + 1);
            ctx.version = nextVersion;

            FilterBuilder fb;
            fb.world          = this.world;
            fb.includeHash    = new TypeHash(this.includeHash.GetValue() ^ ComponentId<T>.hashValue);
            fb.excludeHash    = this.excludeHash;
            fb.context        = ctx;
            fb.contextVersion = nextVersion;
            return fb;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void GrowWith(Context ctx) {
            ArrayHelpers.Grow(ref ctx.with, ctx.with.Length << 1);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public FilterBuilder Without<T>() where T : struct, IComponent {
            var ctx = this.context;
            if (this.contextVersion != ctx.version) {
                FilterBuilderReuseException.Throw();
            }

            var typeId = ComponentId<T>.id;
            var withCount = ctx.withCount;
            if (withCount > 0) {
                var withArr = ctx.with;
                for (var i = withCount - 1; i >= 0; i--) {
                    if (withArr[i] == typeId) {
                        ComponentExistsInFilterException.Throw(typeof(T));
                    }
                }
            }

            var withoutCount = ctx.withoutCount;
            var withoutArr = ctx.without;
            for (var i = withoutCount - 1; i >= 0; i--) {
                if (withoutArr[i] == typeId) {
                    ComponentExistsInFilterException.Throw(typeof(T));
                }
            }

            if (withoutCount == withoutArr.Length) {
                GrowWithout(ctx);
                withoutArr = ctx.without;
            }

            withoutArr[withoutCount] = typeId;
            ctx.withoutCount = withoutCount + 1;
            var nextVersion = unchecked(ctx.version + 1);
            ctx.version = nextVersion;

            FilterBuilder fb;
            fb.world          = this.world;
            fb.includeHash    = this.includeHash;
            fb.excludeHash    = new TypeHash(this.excludeHash.GetValue() ^ ComponentId<T>.hashValue);
            fb.context        = ctx;
            fb.contextVersion = nextVersion;
            return fb;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void GrowWithout(Context ctx) {
            ArrayHelpers.Grow(ref ctx.without, ctx.without.Length << 1);
        }

        public FilterBuilder Copy() {
            if (this.contextVersion != this.context.version) {
                FilterBuilderReuseException.Throw();
            }

            var ctx = RentContext(this.world);

            if (this.context.withCount > ctx.with.Length) {
                ArrayHelpers.Grow(ref ctx.with, this.context.withCount);
            }
            Array.Copy(this.context.with, ctx.with, this.context.withCount);
            ctx.withCount = this.context.withCount;

            if (this.context.withoutCount > ctx.without.Length) {
                Array.Resize(ref ctx.without, this.context.withoutCount);
            }
            Array.Copy(this.context.without, ctx.without, this.context.withoutCount);
            ctx.withoutCount = this.context.withoutCount;

            FilterBuilder fb;
            fb.world          = this.world;
            fb.includeHash    = this.includeHash;
            fb.excludeHash    = this.excludeHash;
            fb.context        = ctx;
            fb.contextVersion = ctx.version;
            return fb;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public FilterBuilder Extend<T>() where T : struct, IFilterExtension {
            var newFilter = default(T).Extend(this);
            return newFilter;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Filter Build() {
            var ctx = this.context;
            if (this.contextVersion != ctx.version) {
                FilterBuilderReuseException.Throw();
            }

            var incVal = this.includeHash.GetValue();
            var excVal = this.excludeHash.GetValue();
            if (!this.world.filterLookupFlat.TryGet(incVal, excVal, out var filter)) {
                filter = this.BuildSlow(incVal, excVal);
            }

            ctx.withCount    = 0;
            ctx.withoutCount = 0;
            unchecked { ctx.version++; }

            ReturnContext(this.world, ctx);

            return filter;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private Filter BuildSlow(long incVal, long excVal) {
            var filter = this.CompleteBuild();
            this.world.filterLookupFlat.Add(incVal, excVal, filter);

            var lookup = this.world.filtersLookup;
            if (lookup.TryGetValue(incVal, out var excludeMap)) {
                excludeMap.Add(excVal, filter, out _);
            } else {
                var newMap = new LongHashMap<Filter>();
                newMap.Add(excVal, filter, out _);
                lookup.Add(incVal, newMap, out _);
            }

            return filter;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal Filter CompleteBuild() {
            var ctx = this.context;
            var withCount = ctx.withCount;
            var includedTypeIds = new int[withCount];
            if (withCount > 0) {
                Array.Copy(ctx.with, 0, includedTypeIds, 0, withCount);
                Array.Sort(includedTypeIds);
            }

            var withoutCount = ctx.withoutCount;
            var excludedTypeIds = new int[withoutCount];
            if (withoutCount > 0) {
                Array.Copy(ctx.without, 0, excludedTypeIds, 0, withoutCount);
                Array.Sort(excludedTypeIds);
            }

            return new Filter(this.world, includedTypeIds, excludedTypeIds);
        }

        [Il2CppSetOption(Option.NullChecks, false)]
        [Il2CppSetOption(Option.ArrayBoundsChecks, false)]
        [Il2CppSetOption(Option.DivideByZeroChecks, false)]
        internal class Context {
            internal int[] with;
            internal int[] without;

            internal int   withCount;
            internal int   withoutCount;

            internal int   version;

            internal static Context CreateDefault() {
                return new Context {
                    with         = new int[16],
                    without      = new int[16],
                    withCount    = 0,
                    withoutCount = 0,
                    version      = 0,
                };
            }
        }
    }
}
