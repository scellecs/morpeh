namespace Scellecs.Morpeh {
    using System;

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Interface | AttributeTargets.Assembly, AllowMultiple = true)]
    public class GenericInjectionResolverAttribute : Attribute {
        public GenericInjectionResolverAttribute(Type baseType) {

        }

        public GenericInjectionResolverAttribute(Type baseType, Type resolverType) {

        }
    }
}