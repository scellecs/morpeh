namespace SourceGenerators.Generators.Injection {
    using Microsoft.CodeAnalysis;
    using MorpehHelpers.Semantic;
    using Utils.Collections;
    using Utils.Semantic;

    public record struct InjectionToGenerate(
        ParentType? Hierarchy,
        string TypeName,
        string? TypeNamespace,
        string GenericParams,
        string GenericConstraints,
        EquatableArray<InjectionField> Fields,
        EquatableArray<StashRequirement> StashRequirements,
        TypeKind TypeKind,
        Accessibility Visibility,
        bool HasInjectionsInParents,
        bool IsSealed
    );
}