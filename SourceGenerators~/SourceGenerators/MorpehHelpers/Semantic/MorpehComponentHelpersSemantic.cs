namespace SourceGenerators.MorpehHelpers.Semantic {
    using System.Runtime.CompilerServices;
    using System.Text;
    using Microsoft.CodeAnalysis;
    using NonSemantic;
    using Utils.Caches;
    using Utils.Collections;
    using Utils.NonSemantic;
    using Utils.Pools;

    public static class MorpehComponentHelpersSemantic {
        private const string INCLUDE_STASH_BACKING_FIELD_PREFIX = "__backingField";
        public static string GetStashSpecializationType(StashVariation variation, string componentDecl) {
            switch (variation) {
                case StashVariation.Tag: {
                    return "Scellecs.Morpeh.TagStash";
                }
                case StashVariation.Disposable: {
                    return StringBuilderPool.Get().Append("Scellecs.Morpeh.DisposableStash<").Append(componentDecl).Append('>').ToStringAndReturn();
                }
                case StashVariation.UnmanagedData: {
                    return StringBuilderPool.Get().Append("Scellecs.Morpeh.UnmanagedStash<").Append(componentDecl).Append('>').ToStringAndReturn();
                }
                case StashVariation.UnmanagedDisposable: {
                    return StringBuilderPool.Get().Append("Scellecs.Morpeh.UnmanagedDisposableStash<").Append(componentDecl).Append('>').ToStringAndReturn();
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
                case StashVariation.UnmanagedData: {
                    return sb.Append("Scellecs.Morpeh.UnmanagedStash<").Append(componentDecl).Append('>');
                }
                case StashVariation.UnmanagedDisposable: {
                    return sb.Append("Scellecs.Morpeh.UnmanagedDisposableStash<").Append(componentDecl).Append('>');
                }
                default: {
                    return sb.Append("Scellecs.Morpeh.Stash<").Append(componentDecl).Append('>');
                }
            }
        }

        public static StringBuilder AppendStashSpecializationType(StringBuilder sb, in StashRequirement stash, bool enableSpecialization) {
            return AppendStashSpecializationType(sb, enableSpecialization ? stash.StashVariation : StashVariation.Data, stash.MetadataClassName);
        }

        public static StringBuilder AppendGetStash(StringBuilder sb, in StashRequirement stash, string world) {
            return sb.Append(stash.MetadataClassName).Append(".GetStash(").Append(world).Append(')');
        }

        public static bool HasLazyStashes(in EquatableArray<StashRequirement> stashes) {
            for (int i = 0, length = stashes.Length; i < length; i++) {
                if (stashes[i].IsLazy) {
                    return true;
                }
            }

            return false;
        }

        public static bool HasEagerStashes(in EquatableArray<StashRequirement> stashes) {
            for (int i = 0, length = stashes.Length; i < length; i++) {
                if (!stashes[i].IsLazy) {
                    return true;
                }
            }

            return false;
        }

        public static void AppendStashMembers(StringBuilder sb, IndentSource indent, in EquatableArray<StashRequirement> stashes, string worldExpression, bool isReadonly, bool enableSpecialization) {
            if (stashes.Length == 0) {
                return;
            }

            sb.AppendLine();
            for (int i = 0, length = stashes.Length; i < length; i++) {
                var stash = stashes[i];
                if (stash.IsLazy) {
                    sb.AppendIndent(indent).Append("private ");
                    AppendStashSpecializationType(sb, stash, enableSpecialization).Append(' ').Append(INCLUDE_STASH_BACKING_FIELD_PREFIX).Append(stash.FieldName).AppendLine(";");
                    sb.AppendIndent(indent).Append(GetFieldAccess(stash)).Append(' ');
                    AppendStashSpecializationType(sb, stash, enableSpecialization).Append(' ').Append(stash.FieldName).AppendLine(" {");
                    using (indent.Scope()) {
                        sb.AppendInlining(MethodImplOptions.AggressiveInlining, indent);
                        sb.AppendIndent(indent).Append("get => this.").Append(INCLUDE_STASH_BACKING_FIELD_PREFIX).Append(stash.FieldName).Append(" ??= ");
                        AppendGetStash(sb, stash, worldExpression).AppendLine(";");
                    }
                    sb.AppendIndent(indent).AppendLine("}");
                } else {
                    sb.AppendIndent(indent).Append(GetFieldAccess(stash)).Append(isReadonly ? " readonly " : " ");
                    AppendStashSpecializationType(sb, stash, enableSpecialization).Append(' ').Append(stash.FieldName).AppendLine(";");
                }
            }
        }

        private static string GetFieldAccess(in StashRequirement stash) {
            switch (stash.ComponentAccessibility) {
                case Accessibility.Public: {
                    return "protected";
                }
                case Accessibility.Internal: {
                    return "private protected";
                }
                default: {
                    return "private";
                }
            }
        }

        public static void AppendStashAssignments(StringBuilder sb, IndentSource indent, in EquatableArray<StashRequirement> stashes, string world) {
            for (int i = 0, length = stashes.Length; i < length; i++) {
                if (stashes[i].IsLazy) {
                    continue;
                }

                sb.AppendIndent(indent).Append(stashes[i].FieldName).Append(" = ");
                AppendGetStash(sb, stashes[i], world).AppendLine(";");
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
                case StashVariation.UnmanagedData: {
                    return StringBuilderPool.Get().Append("GetUnmanagedStash<").Append(componentDecl).Append('>').ToStringAndReturn();
                }
                case StashVariation.UnmanagedDisposable: {
                    return StringBuilderPool.Get().Append("GetUnmanagedDisposableStash<").Append(componentDecl).Append('>').ToStringAndReturn();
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
                case StashVariation.UnmanagedData: {
                    return sb.Append("GetUnmanagedStash<").Append(componentDecl).Append('>');
                }
                case StashVariation.UnmanagedDisposable: {
                    return sb.Append("GetUnmanagedDisposableStash<").Append(componentDecl).Append('>');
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
                StashVariation.UnmanagedData => "Scellecs.Morpeh.IUnmanagedDataComponent",
                StashVariation.UnmanagedDisposable => "Scellecs.Morpeh.IUnmanagedDisposableComponent",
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
                    hasInstanceFieldOrProperty |= !member.IsStatic;
                } else if (kind == SymbolKind.Method) {
                    hasParameterlessDispose |= member.Name == "Dispose" && member is IMethodSymbol { Parameters.Length: 0 };
                }

                if (hasInstanceFieldOrProperty && hasParameterlessDispose) {
                    break;
                }
            }

            if (!hasInstanceFieldOrProperty) {
                return StashVariation.Tag;
            }

            // Component<int> can be unmanaged while Component<T> is not, and the stash type comes from the declaration.
            if (typeSymbol.OriginalDefinition.IsUnmanagedType) {
                return hasParameterlessDispose ? StashVariation.UnmanagedDisposable : StashVariation.UnmanagedData;
            }

            return hasParameterlessDispose ? StashVariation.Disposable : StashVariation.Data;
        }

        internal static bool IsMorpehRootNamespace(INamespaceSymbol? ns) {
            return ns is {
                Name: "Morpeh",
                ContainingNamespace: {
                    Name: "Scellecs",
                    ContainingNamespace.IsGlobalNamespace: true
                }
            };
        }

        internal static bool IsMorpehProvidersNamespace(INamespaceSymbol? ns) {
            return ns is {
                Name: "Providers",
                ContainingNamespace: {
                    Name: "Morpeh",
                    ContainingNamespace: {
                        Name: "Scellecs",
                        ContainingNamespace.IsGlobalNamespace: true
                    }
                }
            };
        }

        public static EquatableArray<StashRequirement> GetStashRequirements(INamedTypeSymbol typeDeclaration, bool isInheritable) {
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

                var isLazy = true;
                if (args.Length > 2 && args[2].Value is bool lazyValue) {
                    isLazy = lazyValue;
                }

                stashes.Add(new StashRequirement(
                    FieldName: fieldName,
                    MetadataClassName: componentTypeSymbol.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                    StashVariation: GetStashVariation(componentTypeSymbol),
                    ComponentAccessibility: isInheritable ? GetEffectiveAccessibility(componentTypeSymbol) : Accessibility.NotApplicable,
                    IsLazy: isLazy));
            }

            return new EquatableArray<StashRequirement>(stashes);
        }

        private static Accessibility GetEffectiveAccessibility(INamedTypeSymbol typeSymbol) {
            var accessibility = Accessibility.Public;

            for (var currentSymbol = typeSymbol; currentSymbol != null; currentSymbol = currentSymbol.ContainingType) {
                switch (currentSymbol.DeclaredAccessibility) {
                    case Accessibility.Public: {
                        break;
                    }
                    case Accessibility.Internal:
                    case Accessibility.ProtectedOrInternal: {
                        accessibility = Accessibility.Internal;
                        break;
                    }
                    default: {
                        return Accessibility.Private;
                    }
                }

                var typeArguments = currentSymbol.TypeArguments;

                for (int i = 0, length = typeArguments.Length; i < length; i++) {
                    if (typeArguments[i] is not INamedTypeSymbol typeArgument) {
                        continue;
                    }

                    switch (GetEffectiveAccessibility(typeArgument)) {
                        case Accessibility.Private: {
                            return Accessibility.Private;
                        }
                        case Accessibility.Internal: {
                            accessibility = Accessibility.Internal;
                            break;
                        }
                    }
                }
            }

            return accessibility;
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
