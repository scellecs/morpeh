namespace SourceGenerators.MorpehHelpers.Semantic {
    using System.Text;
    using Microsoft.CodeAnalysis;
    using NonSemantic;
    using Utils.Caches;
    using Utils.Collections;
    using Utils.Pools;

    public static class MorpehComponentHelpersSemantic {
        public static string GetStashSpecializationType(StashVariation variation, string componentDecl) {
            switch (variation) {
                case StashVariation.Tag: {
                    return "Scellecs.Morpeh.TagStash";
                }
                case StashVariation.Disposable: {
                    return StringBuilderPool.Get().Append("Scellecs.Morpeh.DisposableStash<").Append(componentDecl).Append('>').ToStringAndReturn();
                }
                default: {
                    return StringBuilderPool.Get().Append("Scellecs.Morpeh.Stash<").Append(componentDecl).Append('>').ToStringAndReturn();
                }
            }
        }

        public static StringBuilder AppendStashSpecializationType(StringBuilder sb, StashVariation variation, string componentDecl) {
            switch (variation) {
                case StashVariation.Tag: {
                    return sb.Append("Scellecs.Morpeh.TagStash");
                }
                case StashVariation.Disposable: {
                    return sb.Append("Scellecs.Morpeh.DisposableStash<").Append(componentDecl).Append('>');
                }
                default: {
                    return sb.Append("Scellecs.Morpeh.Stash<").Append(componentDecl).Append('>');
                }
            }
        }

        public static string GetStashSpecializationGetStashMethod(StashVariation variation, string componentDecl) {
            switch (variation) {
                case StashVariation.Tag: {
                    return StringBuilderPool.Get().Append("GetTagStash<").Append(componentDecl).Append('>').ToStringAndReturn();
                }
                case StashVariation.Disposable: {
                    return StringBuilderPool.Get().Append("GetDisposableStash<").Append(componentDecl).Append('>').ToStringAndReturn();
                }
                default: {
                    return StringBuilderPool.Get().Append("GetStash<").Append(componentDecl).Append('>').ToStringAndReturn();
                }
            }
        }

        public static StringBuilder AppendStashSpecializationGetStashMethod(StringBuilder sb, StashVariation variation, string componentDecl) {
            switch (variation) {
                case StashVariation.Tag: {
                    return sb.Append("GetTagStash<").Append(componentDecl).Append('>');
                }
                case StashVariation.Disposable: {
                    return sb.Append("GetDisposableStash<").Append(componentDecl).Append('>');
                }
                default: {
                    return sb.Append("GetStash<").Append(componentDecl).Append('>');
                }
            }
        }

        public static string GetStashSpecializationConstraintInterface(StashVariation variation) {
            return variation switch {
                StashVariation.Tag => "Scellecs.Morpeh.ITagComponent",
                StashVariation.Disposable => "Scellecs.Morpeh.IDisposableComponent",
                _ => "Scellecs.Morpeh.IDataComponent"
            };
        }

        public static bool ImplementsIDisposable(ITypeSymbol typeSymbol) {
            var interfaces = typeSymbol.AllInterfaces;

            for (int i = 0, length = interfaces.Length; i < length; i++) {
                var iface = interfaces[i];
                if (iface.SpecialType == SpecialType.System_IDisposable) {
                    return true;
                }

                if (iface.Name == "IDisposable" &&
                    iface.ContainingNamespace is { Name: "System", ContainingNamespace.IsGlobalNamespace: true }) {
                    return true;
                }
            }

            return false;
        }

        public static StashVariation GetStashVariation(ITypeSymbol? typeSymbol, AttributeData? knownComponentAttribute = null) {
            if (typeSymbol is not { TypeKind: TypeKind.Struct }) {
                return StashVariation.Unknown;
            }

            var ecsComponentAttribute = knownComponentAttribute;
            if (ecsComponentAttribute == null) {
                var attributes = typeSymbol.GetAttributes();

                for (int i = 0, length = attributes.Length; i < length; i++) {
                    if (attributes[i].AttributeClass?.Name == MorpehAttributes.COMPONENT_NAME) {
                        ecsComponentAttribute = attributes[i];
                        break;
                    }
                }
            }

            if (ecsComponentAttribute != null) {
                var args = ecsComponentAttribute.ConstructorArguments;
                if (args.Length >= 3 && args[2].Value is int variation && (StashVariation)variation != StashVariation.Unknown) {
                    return (StashVariation)variation;
                }
            }

            var members = typeSymbol.GetMembers();
            var hasInstanceFieldOrProperty = false;
            var hasParameterlessDispose = false;

            for (int i = 0, length = members.Length; i < length; i++) {
                var member = members[i];
                var kind = member.Kind;
                if (kind is SymbolKind.Field or SymbolKind.Property) {
                    if (!member.IsStatic) {
                        hasInstanceFieldOrProperty = true;
                        if (hasParameterlessDispose) {
                            return StashVariation.Disposable;
                        }
                    }
                } else if (kind == SymbolKind.Method && !hasParameterlessDispose) {
                    if (member.Name == "Dispose" && member is IMethodSymbol { Parameters.Length: 0 }) {
                        hasParameterlessDispose = true;
                        if (hasInstanceFieldOrProperty) {
                            return StashVariation.Disposable;
                        }
                    }
                }
            }

            if (!hasInstanceFieldOrProperty) {
                return StashVariation.Tag;
            }

            return hasParameterlessDispose ? StashVariation.Disposable : StashVariation.Data;
        }

        public static EquatableArray<StashRequirement> GetStashRequirements(INamedTypeSymbol typeDeclaration) {
            var attributes = typeDeclaration.GetAttributes();
            if (attributes.Length == 0) {
                return default;
            }

            var stashes = ThreadStaticListCache<StashRequirement>.GetClear();

            for (int i = 0, length = attributes.Length; i < length; i++) {
                var attribute = attributes[i];

                if (attribute.AttributeClass?.Name != MorpehAttributes.INCLUDE_STASH_NAME) {
                    continue;
                }

                var args = attribute.ConstructorArguments;
                if (args.Length == 0 || args[0].Kind != TypedConstantKind.Type) {
                    continue;
                }

                if (args[0].Value is not INamedTypeSymbol { TypeKind: TypeKind.Struct } componentTypeSymbol) {
                    continue;
                }

                string fieldName;

                if (args.Length > 1 && args[1].Value is string fieldNameValue && !string.IsNullOrEmpty(fieldNameValue)) {
                    fieldName = fieldNameValue;
                } else {
                    var name = componentTypeSymbol.Name;
                    var sb = StringBuilderPool.Get();
                    sb.Append('_').Append(char.ToLower(name[0]));
                    if (name.Length > 1) {
                        sb.Append(name, 1, name.Length - 1);
                    }

                    if (componentTypeSymbol.IsGenericType) {
                        RecursiveGenericWalker.Create(sb, '_').Walk(componentTypeSymbol);
                    }

                    fieldName = sb.ToStringAndReturn();
                }

                stashes.Add(new StashRequirement(
                    FieldName: fieldName,
                    MetadataClassName: componentTypeSymbol.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                    StashVariation: GetStashVariation(componentTypeSymbol)));
            }

            return new EquatableArray<StashRequirement>(stashes);
        }

        private readonly struct RecursiveGenericWalker {
            private readonly StringBuilder sb;
            private readonly char separator;

            private RecursiveGenericWalker(StringBuilder sb, char separator) {
                this.sb = sb;
                this.separator = separator;
            }

            public static RecursiveGenericWalker Create(StringBuilder sb, char separator) => new(sb, separator);

            public void Walk(INamedTypeSymbol typeSymbol) {
                var typeArguments = typeSymbol.TypeArguments;

                for (int j = 0, jlength = typeArguments.Length; j < jlength; j++) {
                    var typeArgument = typeArguments[j];

                    this.sb.Append(this.separator);
                    this.sb.Append(typeArgument.Name);

                    if (typeArgument is INamedTypeSymbol { IsGenericType: true } namedTypeSymbol) {
                        this.Walk(namedTypeSymbol);
                    }
                }
            }
        }
    }
}
