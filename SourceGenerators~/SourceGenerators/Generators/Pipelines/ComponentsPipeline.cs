namespace SourceGenerators.Generators.Pipelines {
    using Components;
    using Microsoft.CodeAnalysis;
    using MorpehHelpers.Semantic;
    using Unity;
    using Utils.Logging;
    using Utils.Semantic;

    public class ComponentsPipeline {
        private const string PIPELINE_NAME = nameof(ComponentsPipeline);

        internal static ComponentToGenerate ExtractComponent(INamedTypeSymbol typeSymbol, AttributeData attribute) {
            Logger.Log(PIPELINE_NAME, nameof(ExtractComponent), $"Transform: {typeSymbol.Name}");

            var initialCapacity      = 16;
            var forceGenerateSlowApi = false;

            var args = attribute.ConstructorArguments;
            if (args.Length >= 1 && args[0].Value is int capacity) {
                initialCapacity = capacity;
            }

            if (args.Length >= 2 && args[1].Value is bool slowApi) {
                forceGenerateSlowApi = slowApi;
            }

            var (genericParams, genericConstraints) = GenericsSemantic.GetGenericParamsAndConstraints(typeSymbol);

            return new ComponentToGenerate(
                Hierarchy: ParentType.FromTypeSymbol(typeSymbol),
                TypeName: typeSymbol.Name,
                TypeNamespace: typeSymbol.GetNamespaceString(),
                GenericParams: genericParams,
                GenericConstraints: genericConstraints,
                InitialCapacity: initialCapacity,
                StashVariation: MorpehComponentHelpersSemantic.GetStashVariation(typeSymbol, attribute),
                Visibility: typeSymbol.DeclaredAccessibility,
                ForceGenerateSlowApi: forceGenerateSlowApi);
        }

        internal static ProviderToGenerate? ExtractProvider(INamedTypeSymbol typeSymbol, AttributeData attribute) {
            Logger.Log(PIPELINE_NAME, nameof(ExtractProvider), $"Transform: {typeSymbol.Name}");

            var monoProviderType = default(INamedTypeSymbol);
            var args = attribute.ConstructorArguments;
            if (args.Length > 0 && args[0].Value is INamedTypeSymbol symbol) {
                monoProviderType = symbol;
            }

            if (monoProviderType is null) {
                return null;
            }

            var (genericParams, genericConstraints) = GenericsSemantic.GetGenericParamsAndConstraints(typeSymbol);

            return new ProviderToGenerate(
                Hierarchy: ParentType.FromTypeSymbol(typeSymbol),
                TypeName: typeSymbol.Name,
                TypeNamespace: typeSymbol.GetNamespaceString(),
                GenericParams: genericParams,
                GenericConstraints: genericConstraints,
                ProviderTypeFullName: monoProviderType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                StashRequirements: MorpehComponentHelpersSemantic.GetStashRequirements(typeSymbol, isInheritable: false),
                ProviderTypeVisibility: monoProviderType.DeclaredAccessibility,
                StashVariation: MorpehComponentHelpersSemantic.GetStashVariation(monoProviderType),
                Visibility: typeSymbol.DeclaredAccessibility);
        }
    }
}
