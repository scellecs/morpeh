namespace SourceGenerators.Generators.Pipelines {
    using Microsoft.CodeAnalysis;
    using MorpehHelpers.Semantic;
    using Systems;
    using Utils.Logging;
    using Utils.Semantic;

    public class SystemsPipeline {
        private const string PIPELINE_NAME = nameof(SystemsPipeline);

        internal static SystemToGenerate ExtractSystem(INamedTypeSymbol typeSymbol, AttributeData attribute) {
            Logger.Log(PIPELINE_NAME, nameof(ExtractSystem), $"Transform: {typeSymbol.Name}");

            var args = attribute.ConstructorArguments;

            var skipCommit = false;
            if (args.Length >= 1 && args[0].Value is bool skipCommitValue) {
                skipCommit = skipCommitValue;
            }

            var alwaysEnabled = false;
            if (args.Length >= 2 && args[1].Value is bool alwaysEnabledValue) {
                alwaysEnabled = alwaysEnabledValue;
            }

            var (genericParams, genericConstraints) = GenericsSemantic.GetGenericParamsAndConstraints(typeSymbol);
            var memberFlags = InspectLifecycleMembers(typeSymbol);

            return new SystemToGenerate(
                Hierarchy: ParentType.FromTypeSymbol(typeSymbol),
                TypeName: typeSymbol.Name,
                TypeNamespace: typeSymbol.GetNamespaceString(),
                GenericParams: genericParams,
                GenericConstraints: genericConstraints,
                StashRequirements: MorpehComponentHelpersSemantic.GetStashRequirements(typeSymbol, isInheritable: false),
                TypeKind: typeSymbol.TypeKind,
                Visibility: typeSymbol.DeclaredAccessibility,
                SkipCommit: skipCommit,
                AlwaysEnabled: alwaysEnabled,
                HasWorldProperty: memberFlags.HasWorldProperty,
                HasOnAwake: memberFlags.HasOnAwake,
                HasDispose: memberFlags.HasDispose);
        }

        internal static SystemUpdateMiddleware ExtractSystemMiddleware(INamedTypeSymbol typeSymbol, AttributeData attribute) {
            Logger.Log(PIPELINE_NAME, nameof(ExtractSystemMiddleware), $"Transform: {typeSymbol.Name}");

            var priority = 0;

            var args = attribute.ConstructorArguments;
            if (args.Length >= 1 && args[0].Value is int priorityValue) {
                priority = priorityValue;
            }

            var isDisposable = MorpehComponentHelpersSemantic.ImplementsIDisposable(typeSymbol);

            return new SystemUpdateMiddleware(
                FullTypeName: typeSymbol.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                Priority: priority,
                IsDisposable: isDisposable);
        }

        internal static SystemUpdateMiddleware? ExtractAssemblySystemMiddleware(Compilation compilation, AttributeData attribute) {
            var args = attribute.ConstructorArguments;
            if (args.Length < 1 || args[0].Value is not INamedTypeSymbol middlewareType) {
                return null;
            }

            if (middlewareType.IsUnboundGenericType || middlewareType.TypeKind is not (TypeKind.Class or TypeKind.Struct)) {
                return null;
            }

            if (!compilation.IsSymbolAccessibleWithin(middlewareType, compilation.Assembly)) {
                return null;
            }

            var priority = 0;
            if (args.Length >= 2 && args[1].Value is int priorityValue) {
                priority = priorityValue;
            }

            Logger.Log(PIPELINE_NAME, nameof(ExtractAssemblySystemMiddleware), $"Transform: {middlewareType.Name}");

            var isDisposable = MorpehComponentHelpersSemantic.ImplementsIDisposable(middlewareType);

            return new SystemUpdateMiddleware(
                FullTypeName: middlewareType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                Priority: priority,
                IsDisposable: isDisposable);
        }

        internal static InitializerToGenerate ExtractInitializer(INamedTypeSymbol typeSymbol) {
            Logger.Log(PIPELINE_NAME, nameof(ExtractInitializer), $"Transform: {typeSymbol.Name}");

            var (genericParams, genericConstraints) = GenericsSemantic.GetGenericParamsAndConstraints(typeSymbol);
            var memberFlags = InspectLifecycleMembers(typeSymbol);

            return new InitializerToGenerate(
                Hierarchy: ParentType.FromTypeSymbol(typeSymbol),
                TypeName: typeSymbol.Name,
                TypeNamespace: typeSymbol.GetNamespaceString(),
                GenericParams: genericParams,
                GenericConstraints: genericConstraints,
                StashRequirements: MorpehComponentHelpersSemantic.GetStashRequirements(typeSymbol, isInheritable: false),
                TypeKind: typeSymbol.TypeKind,
                Visibility: typeSymbol.DeclaredAccessibility,
                HasWorldProperty: memberFlags.HasWorldProperty,
                HasOnAwake: memberFlags.HasOnAwake,
                HasDispose: memberFlags.HasDispose);
        }

        private static LifecycleMemberFlags InspectLifecycleMembers(INamedTypeSymbol typeSymbol) {
            var hasWorld = false;
            var hasOnAwake = false;
            var hasDispose = false;

            for (var current = typeSymbol;
                 current != null && current.SpecialType != SpecialType.System_Object && current.SpecialType != SpecialType.System_ValueType;
                 current = current.BaseType) {
                if (!hasWorld) {
                    var worldMembers = current.GetMembers("World");

                    for (int i = 0, length = worldMembers.Length; i < length; i++) {
                        if (worldMembers[i] is IPropertySymbol) {
                            hasWorld = true;
                            break;
                        }
                    }
                }

                if (!hasOnAwake) {
                    var awakeMembers = current.GetMembers("OnAwake");

                    for (int i = 0, length = awakeMembers.Length; i < length; i++) {
                        if (awakeMembers[i] is IMethodSymbol { Parameters.Length: 0 }) {
                            hasOnAwake = true;
                            break;
                        }
                    }
                }

                if (!hasDispose) {
                    var disposeMembers = current.GetMembers("Dispose");

                    for (int i = 0, length = disposeMembers.Length; i < length; i++) {
                        if (disposeMembers[i] is IMethodSymbol { Parameters.Length: 0 }) {
                            hasDispose = true;
                            break;
                        }
                    }
                }

                if (hasWorld && hasOnAwake && hasDispose) {
                    break;
                }
            }

            return new LifecycleMemberFlags(hasWorld, hasOnAwake, hasDispose);
        }

        private readonly struct LifecycleMemberFlags {
            public readonly bool HasWorldProperty;
            public readonly bool HasOnAwake;
            public readonly bool HasDispose;

            public LifecycleMemberFlags(bool hasWorldProperty, bool hasOnAwake, bool hasDispose) {
                this.HasWorldProperty = hasWorldProperty;
                this.HasOnAwake = hasOnAwake;
                this.HasDispose = hasDispose;
            }
        }
    }
}
