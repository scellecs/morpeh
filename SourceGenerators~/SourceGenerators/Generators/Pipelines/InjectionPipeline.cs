namespace SourceGenerators.Generators.Pipelines {
    using Injection;
    using Microsoft.CodeAnalysis;
    using MorpehHelpers.NonSemantic;
    using Utils.Caches;
    using Utils.Collections;
    using Utils.Logging;
    using Utils.Pools;
    using Utils.Semantic;

    public class InjectionPipeline {
        private const string PIPELINE_NAME = nameof(InjectionPipeline);

        internal static InjectionToGenerate ExtractInjection(INamedTypeSymbol typeSymbol) {
            Logger.Log(PIPELINE_NAME, nameof(ExtractInjection), $"Transform: {typeSymbol.Name}");

            var (genericParams, genericConstraints) = GenericsSemantic.GetGenericParamsAndConstraints(typeSymbol);

            return new InjectionToGenerate(
                Hierarchy: ParentType.FromTypeSymbol(typeSymbol),
                TypeName: typeSymbol.Name,
                TypeNamespace: typeSymbol.GetNamespaceString(),
                GenericParams: genericParams,
                GenericConstraints: genericConstraints,
                Fields: GetInjectionFields(typeSymbol),
                TypeKind: typeSymbol.TypeKind,
                Visibility: typeSymbol.DeclaredAccessibility,
                HasInjectionsInParents: HasInjectionsInParents(typeSymbol),
                IsSealed: typeSymbol.IsSealed);
        }

#if MORPEH_SOURCEGEN_INJECTABLE_SCAN_SLOW
        internal static InjectionToGenerate? ExtractInjectionSlow(INamedTypeSymbol typeSymbol, SyntaxTree targetTree, Microsoft.CodeAnalysis.Text.TextSpan targetSpan) {
            if (!IsCanonicalSlowInjectionPart(typeSymbol, targetTree, targetSpan)) {
                return null;
            }

            var fields = GetInjectionFields(typeSymbol);
            if (fields.Length == 0) {
                return null;
            }

            Logger.Log(PIPELINE_NAME, nameof(ExtractInjectionSlow), $"Transform: {typeSymbol.Name}");

            var (genericParams, genericConstraints) = GenericsSemantic.GetGenericParamsAndConstraints(typeSymbol);

            return new InjectionToGenerate(
                Hierarchy: ParentType.FromTypeSymbol(typeSymbol),
                TypeName: typeSymbol.Name,
                TypeNamespace: typeSymbol.GetNamespaceString(),
                GenericParams: genericParams,
                GenericConstraints: genericConstraints,
                Fields: fields,
                TypeKind: typeSymbol.TypeKind,
                Visibility: typeSymbol.DeclaredAccessibility,
                HasInjectionsInParents: HasInjectionsInParents(typeSymbol),
                IsSealed: typeSymbol.IsSealed);
        }

        private static bool IsCanonicalSlowInjectionPart(INamedTypeSymbol typeSymbol, SyntaxTree targetTree, Microsoft.CodeAnalysis.Text.TextSpan targetSpan) {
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

            return false;
        }
#endif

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

        private static bool HasInjectionsInParents(INamedTypeSymbol typeSymbol) {
            var currentSymbol = typeSymbol.BaseType;

            while (currentSymbol is { TypeKind: TypeKind.Class } && currentSymbol.SpecialType != SpecialType.System_Object) {
#if MORPEH_SOURCEGEN_INJECTABLE_SCAN_SLOW
                var members = currentSymbol.GetMembers();

                for (int i = 0, length = members.Length; i < length; i++) {
                    if (IsInjectableFieldOrPropertySymbol(members[i], out _)) {
                        return true;
                    }
                }
#else
                var attributes = currentSymbol.GetAttributes();

                for (int i = 0, length = attributes.Length; i < length; i++) {
                    if (attributes[i].AttributeClass?.Name == MorpehAttributes.INJECTABLE_NAME) {
                        return true;
                    }
                }
#endif

                currentSymbol = currentSymbol.BaseType;
            }

            return false;
        }

        internal static bool IsInjectableFieldOrPropertySymbol(ISymbol symbol, out INamedTypeSymbol typeSymbol) {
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
