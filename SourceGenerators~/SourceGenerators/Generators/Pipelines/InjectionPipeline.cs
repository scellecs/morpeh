namespace SourceGenerators.Generators.Pipelines {
    using Injection;
    using Microsoft.CodeAnalysis;
    using Microsoft.CodeAnalysis.Text;
    using MorpehHelpers.NonSemantic;
    using MorpehHelpers.Semantic;
    using Utils.Caches;
    using Utils.Collections;
    using Utils.Logging;
    using Utils.Pools;
    using Utils.Semantic;

    public class InjectionPipeline {
        private const string PIPELINE_NAME = nameof(InjectionPipeline);

        internal static InjectionToGenerate? ExtractInjection(INamedTypeSymbol typeSymbol, SyntaxTree targetTree, TextSpan targetSpan) {
            if (!IsCanonicalInjectionPart(typeSymbol, targetTree, targetSpan)) {
                return null;
            }

            var fields = GetInjectionFields(typeSymbol);
            var stashes = GetInjectionStashes(typeSymbol);

#if MORPEH_SOURCEGEN_INJECTABLE_SCAN_SLOW
            if (fields.Length == 0 && stashes.Length == 0) {
                return null;
            }
#endif

            Logger.Log(PIPELINE_NAME, nameof(ExtractInjection), $"Transform: {typeSymbol.Name}");

            var (genericParams, genericConstraints) = GenericsSemantic.GetGenericParamsAndConstraints(typeSymbol);

            return new InjectionToGenerate(
                Hierarchy: ParentType.FromTypeSymbol(typeSymbol),
                TypeName: typeSymbol.Name,
                TypeNamespace: typeSymbol.GetNamespaceString(),
                GenericParams: genericParams,
                GenericConstraints: genericConstraints,
                Fields: fields,
                StashRequirements: stashes,
                TypeKind: typeSymbol.TypeKind,
                Visibility: typeSymbol.DeclaredAccessibility,
                HasInjectionsInParents: HasInjectionsInHierarchy(typeSymbol.BaseType),
                IsSealed: typeSymbol.IsSealed);
        }

        private static bool IsCanonicalInjectionPart(INamedTypeSymbol typeSymbol, SyntaxTree targetTree, TextSpan targetSpan) {
#if MORPEH_SOURCEGEN_INJECTABLE_SCAN_SLOW
            var members = typeSymbol.GetMembers();

            for (int i = 0, length = members.Length; i < length; i++) {
                var member = members[i];
                if (!IsInjectableFieldOrPropertySymbol(member, out _)) {
                    continue;
                }

                var locations = member.Locations;
                if (locations.Length == 0) {
                    return true;
                }

                var loc = locations[0];
                return loc.SourceTree == targetTree && targetSpan.Contains(loc.SourceSpan);
            }

            const string attributeName = MorpehAttributes.INCLUDE_STASH_NAME;
#else
            const string attributeName = MorpehAttributes.INJECTABLE_NAME;
#endif

            var attributes = typeSymbol.GetAttributes();

            for (int i = 0, length = attributes.Length; i < length; i++) {
                var attributeClass = attributes[i].AttributeClass;
                if (attributeClass?.Name != attributeName || !MorpehComponentHelpersSemantic.IsMorpehRootNamespace(attributeClass.ContainingNamespace)) {
                    continue;
                }

                var syntaxRef = attributes[i].ApplicationSyntaxReference;
                return syntaxRef == null || (syntaxRef.SyntaxTree == targetTree && targetSpan.Contains(syntaxRef.Span));
            }

            return false;
        }

        private static EquatableArray<StashRequirement> GetInjectionStashes(INamedTypeSymbol typeSymbol) {
            return FillsStashesItself(typeSymbol) ? default : MorpehComponentHelpersSemantic.GetStashRequirements(typeSymbol, isInheritable: !typeSymbol.IsSealed);
        }

        private static bool FillsStashesItself(INamedTypeSymbol typeSymbol) {
            var attributes = typeSymbol.GetAttributes();

            for (int i = 0, length = attributes.Length; i < length; i++) {
                var attributeClass = attributes[i].AttributeClass;

                switch (attributeClass?.Name) {
                    case MorpehAttributes.SYSTEM_NAME:
                    case MorpehAttributes.INITIALIZER_NAME: {
                        if (MorpehComponentHelpersSemantic.IsMorpehRootNamespace(attributeClass.ContainingNamespace)) {
                            return true;
                        }
                        break;
                    }
                    case MorpehAttributes.MONO_PROVIDER_NAME: {
                        if (MorpehComponentHelpersSemantic.IsMorpehProvidersNamespace(attributeClass.ContainingNamespace)) {
                            return true;
                        }
                        break;
                    }
                }
            }

            return false;
        }

        internal static GenericResolver? ExtractGenericResolver(INamedTypeSymbol typeSymbol, AttributeData attribute) {
            Logger.Log(PIPELINE_NAME, nameof(ExtractGenericResolver), $"Transform: {typeSymbol.Name}");

            var args = attribute.ConstructorArguments;
            if (args.Length != 1 || args[0].Value is not INamedTypeSymbol baseType) {
                return null;
            }

            if (!baseType.IsUnboundGenericType || baseType.TypeKind == TypeKind.Error) {
                return null;
            }

            return new GenericResolver(
                baseType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                typeSymbol.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat));
        }

        internal static GenericResolver? ExtractAssemblyGenericResolver(Compilation compilation, AttributeData attribute) {
            var args = attribute.ConstructorArguments;
            if (args.Length != 2) {
                return null;
            }

            if (args[0].Value is not INamedTypeSymbol baseType || !baseType.IsUnboundGenericType || baseType.TypeKind == TypeKind.Error) {
                return null;
            }

            if (args[1].Value is not INamedTypeSymbol resolverType || resolverType.IsUnboundGenericType || resolverType.TypeKind == TypeKind.Error) {
                return null;
            }

            if (!compilation.IsSymbolAccessibleWithin(resolverType, compilation.Assembly)) {
                return null;
            }

            Logger.Log(PIPELINE_NAME, nameof(ExtractAssemblyGenericResolver), $"Transform: {resolverType.Name}");

            return new GenericResolver(
                baseType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                resolverType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat));
        }

        private static EquatableArray<InjectionField> GetInjectionFields(ITypeSymbol typeSymbol) {
            var fields = ThreadStaticListCache<InjectionField>.GetClear();
            var members = typeSymbol.GetMembers();

            for (int i = 0, length = members.Length; i < length; i++) {
                var symbol = members[i];

                if (!IsInjectableFieldOrPropertySymbol(symbol, out var symbolType)) {
                    continue;
                }

                if (symbolType.IsGenericType) {
                    fields.Add(new InjectionField(
                        Name: symbol.Name,
                        TypeName: symbolType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                        UnboundTypeName: symbolType.ConstructUnboundGenericType().ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                        GenericParams: StringBuilderPool.Get().AppendGenericParams(symbolType).ToStringAndReturn()
                    ));
                } else {
                    fields.Add(new InjectionField(
                        Name: symbol.Name,
                        TypeName: symbolType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                        UnboundTypeName: null,
                        GenericParams: null
                    ));
                }
            }

            return new EquatableArray<InjectionField>(fields);
        }

        internal static bool HasInjectionsInHierarchy(ITypeSymbol? typeSymbol) {
            var currentSymbol = typeSymbol as INamedTypeSymbol;

            while (currentSymbol is { TypeKind: TypeKind.Class } && currentSymbol.SpecialType != SpecialType.System_Object) {
                if (HasInjections(currentSymbol)) {
                    return true;
                }

                currentSymbol = currentSymbol.BaseType;
            }

            return false;
        }

        private static bool HasInjections(INamedTypeSymbol typeSymbol) {
#if MORPEH_SOURCEGEN_INJECTABLE_SCAN_SLOW
            var members = typeSymbol.GetMembers();

            for (int i = 0, length = members.Length; i < length; i++) {
                if (IsInjectableFieldOrPropertySymbol(members[i], out _)) {
                    return true;
                }
            }

            return GetInjectionStashes(typeSymbol).Length > 0;
#else
            var attributes = typeSymbol.GetAttributes();

            for (int i = 0, length = attributes.Length; i < length; i++) {
                if (attributes[i].AttributeClass?.Name == MorpehAttributes.INJECTABLE_NAME) {
                    return true;
                }
            }

            return false;
#endif
        }

        private static bool IsInjectableFieldOrPropertySymbol(ISymbol symbol, out INamedTypeSymbol typeSymbol) {
            if (symbol.IsStatic) {
                typeSymbol = null!;
                return false;
            }

            switch (symbol) {
                case IFieldSymbol fieldSymbol: {
                    return IsInjectableFieldSymbol(fieldSymbol, out typeSymbol);
                }
                case IPropertySymbol propertySymbol: {
                    return IsInjectablePropertySymbol(propertySymbol, out typeSymbol);
                }
                default: {
                    typeSymbol = null!;
                    return false;
                }
            }
        }

        private static bool IsInjectableFieldSymbol(IFieldSymbol fieldSymbol, out INamedTypeSymbol typeSymbol) {
            typeSymbol = null!;

            var attributes = fieldSymbol.GetAttributes();

            for (int i = 0, length = attributes.Length; i < length; i++) {
                if (attributes[i].AttributeClass?.Name != MorpehAttributes.INJECTABLE_NAME) {
                    continue;
                }

                if (fieldSymbol.Type is not INamedTypeSymbol fieldType) {
                    return false;
                }

                typeSymbol = fieldType;
                return true;
            }

            return false;
        }

        private static bool IsInjectablePropertySymbol(IPropertySymbol propertySymbol, out INamedTypeSymbol typeSymbol) {
            typeSymbol = null!;

            var attributes = propertySymbol.GetAttributes();

            for (int i = 0, length = attributes.Length; i < length; i++) {
                if (attributes[i].AttributeClass?.Name != MorpehAttributes.INJECTABLE_NAME) {
                    continue;
                }

                if (propertySymbol.Type is not INamedTypeSymbol propertyType) {
                    return false;
                }

                typeSymbol = propertyType;
                return true;
            }

            return false;
        }
    }
}
