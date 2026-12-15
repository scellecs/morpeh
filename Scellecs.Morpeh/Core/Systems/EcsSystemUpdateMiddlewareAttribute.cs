namespace Scellecs.Morpeh {
    using System;

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Assembly, AllowMultiple = true)]
    public class EcsSystemUpdateMiddlewareAttribute : Attribute {
        public EcsSystemUpdateMiddlewareAttribute(int priority = 0) {

        }

        public EcsSystemUpdateMiddlewareAttribute(Type middlewareType, int priority = 0) {

        }
    }
}