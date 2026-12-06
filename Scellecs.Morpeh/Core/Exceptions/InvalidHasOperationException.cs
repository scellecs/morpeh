namespace Scellecs.Morpeh {
    using System;
    using System.Runtime.CompilerServices;
#if NET5_0_OR_GREATER
    using System.Diagnostics.CodeAnalysis;
#endif
    
    public class InvalidHasOperationException : Exception {
        private InvalidHasOperationException(string message) : base(message) { }
        
#if NET5_0_OR_GREATER
        [DoesNotReturn]
#endif
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void ThrowDisposedEntity(Entity entity, Type type) {
            throw new InvalidHasOperationException($"[MORPEH] You are trying to check '{type}' against a disposed entity {entity}");
        }
    }
}