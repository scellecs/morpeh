namespace SourceGenerators.MorpehHelpers.Semantic {
    using Microsoft.CodeAnalysis;

    public record struct StashRequirement(
        string FieldName, 
        string MetadataClassName, 
        StashVariation StashVariation,
        Accessibility ComponentAccessibility,
        bool IsLazy
    );
}