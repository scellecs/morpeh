namespace SourceGenerators.Utils.Pools {
    using System;
    using System.Text;

    public static class StringBuilderPool {
        private const int INITIAL_CAPACITY = 2048;
        private const int MAX_RETAINED_CAPACITY = 32768;

        [ThreadStatic]
        private static StringBuilder? primary;

        [ThreadStatic]
        private static StringBuilder? secondary;

        public static StringBuilder Get() {
            var sb = primary;
            if (sb != null) {
                primary = null;
                return sb;
            }

            sb = secondary;
            if (sb != null) {
                secondary = null;
                return sb;
            }

            return new StringBuilder(INITIAL_CAPACITY);
        }

        public static void Return(StringBuilder sb) {
            if (sb.Capacity > MAX_RETAINED_CAPACITY) {
                return;
            }

            sb.Clear();

            if (primary == null) {
                primary = sb;
            } else if (secondary == null) {
                secondary = sb;
            }
        }

        public static string ToStringAndReturn(this StringBuilder sb) {
            var result = sb.ToString();
            Return(sb);
            return result;
        }
    }
}
