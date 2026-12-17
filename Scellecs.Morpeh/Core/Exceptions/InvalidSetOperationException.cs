namespace Scellecs.Morpeh {
    using System;
    using System.Runtime.CompilerServices;
#if NET5_0_OR_GREATER
    using System.Diagnostics.CodeAnalysis;
#endif
    
    public class InvalidSetOperationException : Exception {
        private InvalidSetOperationException(string message) : base(message) { }
        
#if NET5_0_OR_GREATER
        [DoesNotReturn]
#endif
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void ThrowDisposedEntity(Entity entity, Type type) {
            throw new InvalidSetOperationException($"[MORPEH] You are trying to set '{type}' to a disposed entity {entity}");
        }
        
#if NET5_0_OR_GREATER
        [DoesNotReturn]
#endif
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void ThrowInvalidComponentType(Entity entity, Type expectedType, Type actualType) {
            throw new InvalidSetOperationException($"[MORPEH] You are trying to set '{actualType}' to '{expectedType}' component of entity {entity}");
        }
    }
}