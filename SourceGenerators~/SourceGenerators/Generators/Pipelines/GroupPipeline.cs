namespace SourceGenerators.Generators.Pipelines {
    using Microsoft.CodeAnalysis;
    using MorpehHelpers.NonSemantic;
    using MorpehHelpers.Semantic;
    using SystemsGroup;
    using SystemsGroupRunner;
    using Utils.Caches;
    using Utils.Collections;
    using Utils.Logging;
    using Utils.Semantic;

    public class GroupPipeline {
        private const string PIPELINE_NAME = nameof(GroupPipeline);

        internal static SystemsGroupToGenerate ExtractSystemsGroup(INamedTypeSymbol typeSymbol, AttributeData groupAttribute) {
            Logger.Log(PIPELINE_NAME, nameof(ExtractSystemsGroup), $"Transform: {typeSymbol.Name}");

            var systemsGroupFields = ThreadStaticListCache<SystemsGroupField>.GetClear();
            var hasRegistrations   = false;

            var members = typeSymbol.GetMembers();

            for (int i = 0, length = members.Length; i < length; i++) {
                if (members[i] is not IFieldSymbol fieldSymbol) {
                    continue;
                }

                var fieldType = fieldSymbol.Type;
                var fieldTypeName = fieldType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
                var registerAs = default(string);

                var attributes = fieldSymbol.GetAttributes();

                for (int j = 0, jlength = attributes.Length; j < jlength; j++) {
                    var attribute = attributes[j];

                    if (attribute.AttributeClass?.Name != MorpehAttributes.REGISTER_NAME) {
                        continue;
                    }

                    var attributeArgs = attribute.ConstructorArguments;
                    if (attributeArgs.Length > 0 && attributeArgs[0].Value is INamedTypeSymbol registerSymbolArg) {
                        registerAs = registerSymbolArg.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
                    } else if (fieldType is INamedTypeSymbol) {
                        registerAs = fieldTypeName;
                    }

                    hasRegistrations = true;
                    break;
                }

                var typeAttributes = fieldType.GetAttributes();
                var fieldKind = SystemsGroupFieldKind.Constructible;
                var isInjectable = false;
#if MORPEH_SOURCEGEN_INJECTABLE_SCAN_SLOW
                isInjectable = IsInjectable(fieldType);
#endif

                for (int j = 0, jlength = typeAttributes.Length; j < jlength; j++) {
                    var attributeName = typeAttributes[j].AttributeClass?.Name;

                    switch (attributeName) {
                        case MorpehAttributes.SYSTEM_NAME: {
                            fieldKind = SystemsGroupFieldKind.System;
                            break;
                        }
                        case MorpehAttributes.INITIALIZER_NAME: {
                            fieldKind = SystemsGroupFieldKind.Initializer;
                            break;
                        }
#if !MORPEH_SOURCEGEN_INJECTABLE_SCAN_SLOW
                        case MorpehAttributes.INJECTABLE_NAME: {
                            isInjectable = true;
                            break;
                        }
#endif
                    }
                }

                if (fieldKind == SystemsGroupFieldKind.Constructible && MorpehComponentHelpersSemantic.ImplementsIDisposable(fieldType)) {
                    fieldKind = SystemsGroupFieldKind.Disposable;
                }

                systemsGroupFields.Add(new SystemsGroupField(
                    Name: fieldSymbol.Name,
                    TypeName: fieldTypeName,
                    RegisterAs: registerAs,
                    FieldKind: fieldKind,
                    IsInjectable: isInjectable));
            }

            var generateUpdateMethod = false;
            var inlineUpdateCalls    = false;

            var args = groupAttribute.ConstructorArguments;
            if (args.Length >= 1 && args[0].Value is bool generateUpdateMethodValue) {
                generateUpdateMethod = generateUpdateMethodValue;
            }

            if (args.Length >= 2 && args[1].Value is bool inlineUpdateMethodsValue) {
                inlineUpdateCalls = inlineUpdateMethodsValue;
            }

            return new SystemsGroupToGenerate(
                Hierarchy: ParentType.FromTypeSymbol(typeSymbol),
                TypeName: typeSymbol.Name,
                TypeNamespace: typeSymbol.GetNamespaceString(),
                Fields: new EquatableArray<SystemsGroupField>(systemsGroupFields),
                TypeKind: typeSymbol.TypeKind,
                Visibility: typeSymbol.DeclaredAccessibility,
                HasRegistrations: hasRegistrations,
                GenerateUpdateMethod: generateUpdateMethod,
                InlineUpdateCalls: inlineUpdateCalls);
        }

        internal static SystemsGroupUpdateMiddleware ExtractGroupMiddleware(INamedTypeSymbol typeSymbol, AttributeData attribute) {
            Logger.Log(PIPELINE_NAME, nameof(ExtractGroupMiddleware), $"Transform: {typeSymbol.Name}");

            var priority = 0;

            var args = attribute.ConstructorArguments;
            if (args.Length >= 1 && args[0].Value is int priorityValue) {
                priority = priorityValue;
            }

            var isDisposable = MorpehComponentHelpersSemantic.ImplementsIDisposable(typeSymbol);

            return new SystemsGroupUpdateMiddleware(
                FullTypeName: typeSymbol.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                Priority: priority,
                IsDisposable: isDisposable);
        }

        internal static SystemsGroupUpdateMiddleware? ExtractAssemblyGroupMiddleware(Compilation compilation, AttributeData attribute) {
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

            Logger.Log(PIPELINE_NAME, nameof(ExtractAssemblyGroupMiddleware), $"Transform: {middlewareType.Name}");

            var isDisposable = MorpehComponentHelpersSemantic.ImplementsIDisposable(middlewareType);

            return new SystemsGroupUpdateMiddleware(
                FullTypeName: middlewareType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                Priority: priority,
                IsDisposable: isDisposable);
        }

        internal static RunnerToGenerate ExtractRunner(INamedTypeSymbol typeSymbol, AttributeData attribute) {
            Logger.Log(PIPELINE_NAME, nameof(ExtractRunner), $"Transform: {typeSymbol.Name}");

            var fields = ThreadStaticListCache<RunnerField>.GetClear();
            var typeMembers = typeSymbol.GetMembers();

            for (int i = 0, length = typeMembers.Length; i < length; i++) {
                if (typeMembers[i] is not IFieldSymbol fieldSymbol) {
                    continue;
                }

                if (fieldSymbol.Type is not INamedTypeSymbol fieldTypeSymbol) {
                    continue;
                }

                fields.Add(new RunnerField(
                    Name: fieldSymbol.Name,
                    TypeName: fieldTypeSymbol.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)));
            }

            var generateUpdateMethod = true;

            var args = attribute.ConstructorArguments;
            if (args.Length >= 1 && args[0].Value is bool generateUpdateMethodValue) {
                generateUpdateMethod = generateUpdateMethodValue;
            }

            return new RunnerToGenerate(
                Hierarchy: ParentType.FromTypeSymbol(typeSymbol),
                TypeName: typeSymbol.Name,
                TypeNamespace: typeSymbol.GetNamespaceString(),
                Fields: new EquatableArray<RunnerField>(fields),
                TypeKind: typeSymbol.TypeKind,
                Visibility: typeSymbol.DeclaredAccessibility,
                GenerateUpdateMethod: generateUpdateMethod);
        }

#if MORPEH_SOURCEGEN_INJECTABLE_SCAN_SLOW
        private static bool IsInjectable(ITypeSymbol typeSymbol) {
            var currentSymbol = typeSymbol;

            while (currentSymbol is { TypeKind: TypeKind.Class } && currentSymbol.SpecialType != SpecialType.System_Object) {
                var members = currentSymbol.GetMembers();

                for (int i = 0, length = members.Length; i < length; i++) {
                    if (members[i] is not IFieldSymbol fieldSymbol || fieldSymbol.IsStatic) {
                        continue;
                    }

                    var attributes = fieldSymbol.GetAttributes();

                    for (int j = 0, attributesLength = attributes.Length; j < attributesLength; j++) {
                        if (attributes[j].AttributeClass?.Name == MorpehAttributes.INJECTABLE_NAME) {
                            return true;
                        }
                    }
                }

                currentSymbol = currentSymbol.BaseType;
            }

            return false;
        }
#endif
    }
}
