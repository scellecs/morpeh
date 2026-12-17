namespace SourceGenerators.Utils.NonSemantic {
    using System.Text;
    using Pools;
    using Semantic;

    public static class HintNameHelper {
        private const int MAX_PREFIX_LENGTH = 140;

        public static string Build(
            string? typeNamespace,
            ParentType? hierarchy,
            string typeName,
            string? genericParams,
            string suffix) {
            var sb = StringBuilderPool.Get();

            if (!string.IsNullOrEmpty(typeNamespace)) {
                AppendSanitized(sb, typeNamespace!);
                sb.Append('.');
            }

            var current = hierarchy;

            while (current != null) {
                AppendSanitized(sb, current.TypeNameWithGenerics);
                sb.Append('.');
                current = current.Child;
            }

            AppendSanitized(sb, typeName);

            if (!string.IsNullOrEmpty(genericParams)) {
                var arity = CountGenericArity(genericParams!);
                sb.Append('_').Append(arity);
            }

            if (sb.Length > MAX_PREFIX_LENGTH) {
                var hash = ComputeFnv1a64(sb);
                sb.Length = MAX_PREFIX_LENGTH;
                sb.Append('_');
                AppendHex64(sb, hash);
            }

            sb.Append('.').Append(suffix).Append(".gen.cs");
            return sb.ToStringAndReturn();
        }

        private static void AppendSanitized(StringBuilder sb, string text) {
            for (int i = 0, length = text.Length; i < length; i++) {
                var c = text[i];
                if ((c >= 'a' && c <= 'z') ||
                    (c >= 'A' && c <= 'Z') ||
                    (c >= '0' && c <= '9') ||
                    c == '.' || c == '_' || c == '-') {
                    sb.Append(c);
                } else if (c == '<' || c == '>' || c == ',' || c == ' ' || c == ':') {
                    sb.Append('_');
                }
            }
        }

        private static int CountGenericArity(string genericParams) {
            var depth = 0;
            var commas = 0;

            for (int i = 0, length = genericParams.Length; i < length; i++) {
                var c = genericParams[i];
                if (c == '<') {
                    depth++;
                } else if (c == '>') {
                    depth--;
                } else if (c == ',' && depth == 1) {
                    commas++;
                }
            }

            return commas + 1;
        }

        private static ulong ComputeFnv1a64(StringBuilder sb) {
            var hash = 14695981039346656037UL;

            for (int i = 0, length = sb.Length; i < length; i++) {
                hash ^= sb[i];
                hash *= 1099511628211UL;
            }

            return hash;
        }

        private static void AppendHex64(StringBuilder sb, ulong value) {
            const string Hex = "0123456789abcdef";

            for (var shift = 60; shift >= 0; shift -= 4) {
                sb.Append(Hex[(int)((value >> shift) & 0xFUL)]);
            }
        }
    }
}
