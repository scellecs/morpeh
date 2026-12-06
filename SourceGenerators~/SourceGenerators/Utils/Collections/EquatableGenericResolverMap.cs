namespace SourceGenerators.Utils.Collections {
    using System;
    using System.Collections.Immutable;
    using Generators.Injection;

    public readonly struct EquatableGenericResolverMap : IEquatable<EquatableGenericResolverMap> {
        public static readonly EquatableGenericResolverMap Empty = new EquatableGenericResolverMap(null);

        private readonly GenericResolver[]? entries;

        private EquatableGenericResolverMap(GenericResolver[]? entries) {
            this.entries = entries;
        }

        public bool IsEmpty => this.entries == null || this.entries.Length == 0;

        public static EquatableGenericResolverMap FromImmutableArray(ImmutableArray<GenericResolver?> resolvers) {
            var count = 0;

            for (int i = 0, length = resolvers.Length; i < length; i++) {
                if (resolvers[i].HasValue) {
                    count++;
                }
            }

            if (count == 0) {
                return Empty;
            }

            var array = new GenericResolver[count];
            var idx = 0;

            for (int i = 0, length = resolvers.Length; i < length; i++) {
                if (resolvers[i].HasValue) {
                    array[idx++] = resolvers[i]!.Value;
                }
            }

            Array.Sort(array, static (a, b) => {
                var cmp = string.CompareOrdinal(a.BaseTypeName, b.BaseTypeName);
                return cmp != 0 ? cmp : string.CompareOrdinal(a.ResolverTypeName, b.ResolverTypeName);
            });

            var uniqueCount = 1;

            for (var i = 1; i < count; i++) {
                if (!string.Equals(array[i].BaseTypeName, array[uniqueCount - 1].BaseTypeName, StringComparison.Ordinal)) {
                    array[uniqueCount++] = array[i];
                }
            }

            if (uniqueCount != count) {
                var trimmed = new GenericResolver[uniqueCount];
                Array.Copy(array, trimmed, uniqueCount);
                array = trimmed;
            }

            return new EquatableGenericResolverMap(array);
        }

        public bool TryGetValue(string baseTypeName, out string resolverTypeName) {
            var items = this.entries;
            if (items == null || items.Length == 0) {
                resolverTypeName = string.Empty;
                return false;
            }

            var lo = 0;
            var hi = items.Length - 1;

            while (lo <= hi) {
                var mid = lo + ((hi - lo) >> 1);
                var cmp = string.CompareOrdinal(items[mid].BaseTypeName, baseTypeName);
                if (cmp == 0) {
                    resolverTypeName = items[mid].ResolverTypeName;
                    return true;
                }

                if (cmp < 0) {
                    lo = mid + 1;
                } else {
                    hi = mid - 1;
                }
            }

            resolverTypeName = string.Empty;
            return false;
        }

        public bool Equals(EquatableGenericResolverMap other) {
            var a = this.entries;
            var b = other.entries;
            if (ReferenceEquals(a, b)) {
                return true;
            }

            var lenA = a?.Length ?? 0;
            var lenB = b?.Length ?? 0;
            if (lenA != lenB) {
                return false;
            }

            for (var i = 0; i < lenA; i++) {
                if (!a![i].Equals(b![i])) {
                    return false;
                }
            }

            return true;
        }

        public override bool Equals(object? obj) => obj is EquatableGenericResolverMap other && this.Equals(other);

        public override int GetHashCode() {
            var items = this.entries;
            if (items == null || items.Length == 0) {
                return 0;
            }

            unchecked {
                var hash = items.Length * 397;

                for (int i = 0, length = items.Length; i < length; i++) {
                    hash = hash * 31 + items[i].GetHashCode();
                }

                return hash;
            }
        }

        public static bool operator ==(EquatableGenericResolverMap left, EquatableGenericResolverMap right) => left.Equals(right);
        public static bool operator !=(EquatableGenericResolverMap left, EquatableGenericResolverMap right) => !left.Equals(right);
    }
}
