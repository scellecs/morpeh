namespace Scellecs.Morpeh {
    using System;
    using System.Runtime.CompilerServices;
#if NET5_0_OR_GREATER
    using System.Diagnostics.CodeAnalysis;
#endif
    
    public class InvalidAddOperationException : Exception {
        private InvalidAddOperationException(string message) : base(message) { }
        
#if NET5_0_OR_GREATER
        [DoesNotReturn]
#endif
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void ThrowDisposedEntity(Entity entity, Type type) {
            throw new InvalidAddOperationException($"[MORPEH] You are trying to add '{type}' to a disposed entity {entity}");
        }
        
#if NET5_0_OR_GREATER
        [DoesNotReturn]
#endif
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void ThrowAlreadyExists(Entity entity, Type type) {
            throw new InvalidAddOperationException($"[MORPEH] You are trying to add already existing '{type}' to {entity}");
        }
    }
}