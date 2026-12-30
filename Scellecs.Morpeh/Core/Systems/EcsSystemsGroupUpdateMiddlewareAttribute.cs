namespace Scellecs.Morpeh {
    using System;

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Assembly, AllowMultiple = true)]
    public class EcsSystemsGroupUpdateMiddlewareAttribute : Attribute {
        public EcsSystemsGroupUpdateMiddlewareAttribute(int priority = 0) {

        }

        public EcsSystemsGroupUpdateMiddlewareAttribute(Type middlewareType, int priority = 0) {

        }
    }
}
