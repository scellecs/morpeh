namespace Scellecs.Morpeh {
    using System;
    using System.Runtime.CompilerServices;
#if NET5_0_OR_GREATER
    using System.Diagnostics.CodeAnalysis;
#endif
    
    public class InvalidGetOperationException : Exception {
        private InvalidGetOperationException(string message) : base(message) { }
        
#if NET5_0_OR_GREATER
        [DoesNotReturn]
#endif
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void ThrowDisposedEntity(Entity entity, Type type) {
            throw new InvalidGetOperationException($"[MORPEH] You are trying to get '{type}' from a disposed entity {entity}");
        }
        
#if NET5_0_OR_GREATER
        [DoesNotReturn]
#endif
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void ThrowMissing(Entity entity, Type type) {
            throw new InvalidGetOperationException($"[MORPEH] You are trying to get missing '{type}' from {entity}");
        }
    }
}