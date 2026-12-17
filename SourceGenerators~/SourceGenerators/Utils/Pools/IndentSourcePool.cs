namespace SourceGenerators.Utils.Pools {
    using System;
    using NonSemantic;

    public static class IndentSourcePool {
        [ThreadStatic]
        private static IndentSource? cached;

        public static IndentSource Get() {
            var indent = cached;
            if (indent != null) {
                cached = null;
                return indent;
            }

            return new IndentSource();
        }

        public static void Return(IndentSource indent) {
            indent.Reset();
            cached = indent;
        }
    }
}
