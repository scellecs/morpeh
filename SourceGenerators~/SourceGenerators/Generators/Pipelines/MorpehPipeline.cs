namespace SourceGenerators.Generators.Pipelines {
    using System;
    using System.Collections.Generic;
    using System.Collections.Immutable;
    using System.Threading;
    using Components;
    using Injection;
    using Microsoft.CodeAnalysis;
    using Microsoft.CodeAnalysis.CSharp;
    using Microsoft.CodeAnalysis.CSharp.Syntax;
    using MorpehHelpers.NonSemantic;
    using Options;
    using Systems;
    using SystemsGroup;
    using SystemsGroupRunner;
    using Unity;
    using Utils.Caches;
    using Utils.Collections;
    using Utils.Logging;
    using Utils.NonSemantic;

    [Generator]
    public class MorpehPipeline : IIncrementalGenerator {
        private const string PIPELINE_NAME = nameof(MorpehPipeline);

        public void Initialize(IncrementalGeneratorInitializationContext context) {
            var options = context.ParseOptionsProvider
                .Select(static (parseOptions, _) => PreprocessorOptionsData.FromParseOptions(parseOptions));

            var extractedFiles = context.SyntaxProvider.CreateSyntaxProvider(
                    predicate: static (node, _) => node is CompilationUnitSyntax cu && HasMorpehCandidateInCompilationUnit(cu),
                    transform: static (ctx, ct) => ExtractMorpehFile(ctx, ct))
                .WithTrackingName(TrackingNames.FIRST_PASS);

            var globalFiles = extractedFiles
                .Where(static file => file != null && file.HasGlobalMetadata)
                .Collect();

            var assemblyMetadata = context.CompilationProvider
                .Select(static (compilation, ct) => CollectAssemblyMetadata(compilation, ct));

            var assemblySystemMiddlewares = assemblyMetadata
                .Select(static (meta, _) => meta.SystemMiddlewares);

            var assemblyGroupMiddlewares = assemblyMetadata
                .Select(static (meta, _) => meta.GroupMiddlewares);

            var assemblyGenericResolvers = assemblyMetadata
                .Select(static (meta, _) => meta.GenericResolvers);

            var systemContext = globalFiles
                .Combine(assemblySystemMiddlewares)
                .Combine(options)
                .Select(static (pair, ct) => SystemGenContext.Build(pair.Left.Left, pair.Left.Right, pair.Right, ct));

            var groupContext = globalFiles
                .Combine(assemblyGroupMiddlewares)
                .Combine(options)
                .Select(static (pair, ct) => GroupGenContext.Build(pair.Left.Left, pair.Left.Right, pair.Right, ct));

            var localGenericResolvers = globalFiles
                .Select(static (files, ct) => BuildGenericResolvers(files, ct));

            var genericResolvers = localGenericResolvers
                .Combine(assemblyGenericResolvers)
                .Select(static (pair, _) => EquatableGenericResolverMap.Merge(pair.Left, pair.Right));

            var optionsOnlyFiles = extractedFiles
                .Where(static file => file != null && file.HasOptionsOnlyOutput)
                .Combine(options);

            var systemFiles = extractedFiles
                .Where(static file => file != null && file.HasSystems)
                .Combine(systemContext);

            var groupFiles = extractedFiles
                .Where(static file => file != null && file.HasGroups)
                .Combine(groupContext);

            var genericInjectionFiles = extractedFiles
                .Where(static file => file != null && file.HasGenericInjections)
                .Combine(genericResolvers);

            context.RegisterSourceOutput(optionsOnlyFiles, static (spc, pair) => {
                var items = pair.Left!.Items;
                var opts = pair.Right;

                for (int i = 0, length = items.Length; i < length; i++) {
                    var item = items[i];
                    if (item.Component.HasValue) {
                        ComponentSourceGenerator.Generate(spc, item.Component.Value, opts);
                    }

                    if (item.Provider.HasValue && opts.IsUnity) {
                        MonoProviderSourceGenerator.Generate(spc, item.Provider.Value, opts);
                    }

                    if (item.Initializer.HasValue) {
                        InitializerSourceGenerator.Generate(spc, item.Initializer.Value, opts);
                    }

                    if (item.Runner.HasValue) {
                        SystemsGroupRunnerSourceGenerator.Generate(spc, item.Runner.Value, opts);
                    }

                    if (item.Injection.HasValue && !item.HasGenericInjection) {
                        InjectionSourceGenerator.Generate(spc, item.Injection.Value, EquatableGenericResolverMap.Empty);
                    }
                }
            });

            context.RegisterSourceOutput(systemFiles, static (spc, pair) => {
                var items = pair.Left!.Items;
                var ctx = pair.Right;

                for (int i = 0, length = items.Length; i < length; i++) {
                    var system = items[i].System;
                    if (system.HasValue) {
                        SystemSourceGenerator.Generate(spc, system.Value, ctx.Middlewares, ctx.Options);
                    }
                }
            });

            context.RegisterSourceOutput(groupFiles, static (spc, pair) => {
                var items = pair.Left!.Items;
                var ctx = pair.Right;

                for (int i = 0, length = items.Length; i < length; i++) {
                    var group = items[i].SystemsGroup;
                    if (group.HasValue) {
                        SystemsGroupSourceGenerator.Generate(spc, group.Value, ctx.Middlewares, ctx.Options);
                    }
                }
            });

            context.RegisterSourceOutput(genericInjectionFiles, static (spc, pair) => {
                var items = pair.Left!.Items;
                var resolvers = pair.Right;

                for (int i = 0, length = items.Length; i < length; i++) {
                    var item = items[i];
                    if (item.Injection.HasValue && item.HasGenericInjection) {
                        InjectionSourceGenerator.Generate(spc, item.Injection.Value, resolvers);
                    }
                }
            });
        }

        private static bool HasMorpehCandidateInCompilationUnit(CompilationUnitSyntax cu) {
            var hasAlias = HasAnyUsingAlias(cu.Usings);
            return HasMorpehCandidateInMembers(cu.Members, hasAlias);
        }

        private static bool HasMorpehCandidateInMembers(SyntaxList<MemberDeclarationSyntax> members, bool enclosingHasAlias) {
            for (int i = 0, length = members.Count; i < length; i++) {
                var member = members[i];

                if (member is BaseNamespaceDeclarationSyntax nsDecl) {
                    var nsHasAlias = enclosingHasAlias || HasAnyUsingAlias(nsDecl.Usings);
                    if (HasMorpehCandidateInMembers(nsDecl.Members, nsHasAlias)) {
                        return true;
                    }
                } else if (member is ClassDeclarationSyntax or StructDeclarationSyntax) {
                    var typeDecl = (TypeDeclarationSyntax)member;
                    if (IsMorpehCandidateType(typeDecl, enclosingHasAlias)) {
                        return true;
                    }

                    if (typeDecl.Members.Count > 0 && HasMorpehCandidateInMembers(typeDecl.Members, enclosingHasAlias)) {
                        return true;
                    }
                }
            }

            return false;
        }

        private static bool HasAnyUsingAlias(SyntaxList<UsingDirectiveSyntax> usings) {
            for (int i = 0, length = usings.Count; i < length; i++) {
                if (usings[i].Alias != null) {
                    return true;
                }
            }

            return false;
        }

        private static bool IsMorpehCandidateType(TypeDeclarationSyntax typeDecl, bool enclosingHasAlias) {
            var isStruct = typeDecl is StructDeclarationSyntax;
            var isClass = !isStruct;

            var attrLists = typeDecl.AttributeLists;
            if (attrLists.Count > 0) {
                for (int i = 0, listCount = attrLists.Count; i < listCount; i++) {
                    var attrs = attrLists[i].Attributes;

                    for (int j = 0, attrCount = attrs.Count; j < attrCount; j++) {
                        var ident = GetRightmostIdentifier(attrs[j].Name);
                        if (ident == null) {
                            continue;
                        }

                        if (IsKnownMorpehAttributeName(ident, isClass, isStruct)) {
                            return true;
                        }
                    }
                }

                if (enclosingHasAlias && HasMatchingUsingAlias(typeDecl, attrLists)) {
                    return true;
                }
            }

#if MORPEH_SOURCEGEN_INJECTABLE_SCAN_SLOW
            if (isClass && MayHaveInjectableMember(typeDecl, enclosingHasAlias)) {
                return true;
            }
#endif

            return false;
        }

#if MORPEH_SOURCEGEN_INJECTABLE_SCAN_SLOW
        private static bool MayHaveInjectableMember(TypeDeclarationSyntax typeDecl, bool enclosingHasAlias) {
            var members = typeDecl.Members;

            for (int i = 0, length = members.Count; i < length; i++) {
                var member = members[i];
                if (member is not (FieldDeclarationSyntax or PropertyDeclarationSyntax)) {
                    continue;
                }

                var attrLists = member.AttributeLists;
                if (attrLists.Count == 0) {
                    continue;
                }

                if (CanHaveGlobalAlias(typeDecl)) {
                    return true;
                }

                for (int j = 0, listCount = attrLists.Count; j < listCount; j++) {
                    var attrs = attrLists[j].Attributes;

                    for (int k = 0, attrCount = attrs.Count; k < attrCount; k++) {
                        if (GetRightmostIdentifier(attrs[k].Name) is MorpehAttributes.INJECTABLE_SHORT_NAME or MorpehAttributes.INJECTABLE_NAME) {
                            return true;
                        }
                    }
                }

                if (enclosingHasAlias && HasMatchingUsingAlias(typeDecl, attrLists)) {
                    return true;
                }
            }

            return false;
        }

        private static bool CanHaveGlobalAlias(SyntaxNode node) {
            return node.SyntaxTree.Options is CSharpParseOptions { LanguageVersion: >= LanguageVersion.CSharp10 };
        }
#endif

        private static void CollectCandidateTypes(SyntaxList<MemberDeclarationSyntax> members, bool enclosingHasAlias, List<TypeDeclarationSyntax> results) {
            for (int i = 0, length = members.Count; i < length; i++) {
                var member = members[i];

                if (member is BaseNamespaceDeclarationSyntax nsDecl) {
                    var nsHasAlias = enclosingHasAlias || HasAnyUsingAlias(nsDecl.Usings);
                    CollectCandidateTypes(nsDecl.Members, nsHasAlias, results);
                } else if (member is ClassDeclarationSyntax or StructDeclarationSyntax) {
                    var typeDecl = (TypeDeclarationSyntax)member;
                    if (IsMorpehCandidateType(typeDecl, enclosingHasAlias)) {
                        results.Add(typeDecl);
                    }

                    if (typeDecl.Members.Count > 0) {
                        CollectCandidateTypes(typeDecl.Members, enclosingHasAlias, results);
                    }
                }
            }
        }

        private static string? GetRightmostIdentifier(NameSyntax name) {
            switch (name) {
                case IdentifierNameSyntax id: {
                    return id.Identifier.ValueText;
                }
                case QualifiedNameSyntax qn: {
                    return qn.Right.Identifier.ValueText;
                }
                case AliasQualifiedNameSyntax aqn: {
                    return aqn.Name.Identifier.ValueText;
                }
                default: {
                    return null;
                }
            }
        }

        private static bool IsKnownMorpehAttributeName(string ident, bool isClass, bool isStruct) {
            switch (ident) {
                case "EcsComponent":
                case "EcsComponentAttribute": {
                    return isStruct;
                }
                case "MonoProvider":
                case "MonoProviderAttribute":
                case "EcsSystemsGroupRunner":
                case "EcsSystemsGroupRunnerAttribute":
                case "Injectable":
                case "InjectableAttribute":
                case "GenericInjectionResolver":
                case "GenericInjectionResolverAttribute": {
                    return isClass;
                }
                case "EcsSystem":
                case "EcsSystemAttribute":
                case "EcsInitializer":
                case "EcsInitializerAttribute":
                case "EcsSystemsGroup":
                case "EcsSystemsGroupAttribute":
                case "EcsSystemUpdateMiddleware":
                case "EcsSystemUpdateMiddlewareAttribute":
                case "EcsSystemsGroupUpdateMiddleware":
                case "EcsSystemsGroupUpdateMiddlewareAttribute": {
                    return true;
                }
                default: {
                    return false;
                }
            }
        }

        private static bool HasMatchingUsingAlias(SyntaxNode node, SyntaxList<AttributeListSyntax> attrLists) {
            var current = node.Parent;

            while (current != null) {
                SyntaxList<UsingDirectiveSyntax> usings;
                if (current is BaseNamespaceDeclarationSyntax nsDecl) {
                    usings = nsDecl.Usings;
                } else if (current is CompilationUnitSyntax cu) {
                    usings = cu.Usings;
                } else {
                    current = current.Parent;
                    continue;
                }

                for (int u = 0, uLen = usings.Count; u < uLen; u++) {
                    var alias = usings[u].Alias;
                    if (alias == null) {
                        continue;
                    }

                    var aliasName = alias.Name.Identifier.ValueText;

                    for (int i = 0, listCount = attrLists.Count; i < listCount; i++) {
                        var attrs = attrLists[i].Attributes;

                        for (int j = 0, attrCount = attrs.Count; j < attrCount; j++) {
                            var ident = GetRightmostIdentifier(attrs[j].Name);
                            if (ident == null) {
                                continue;
                            }

                            if (string.Equals(aliasName, ident, StringComparison.Ordinal) ||
                                (aliasName.Length == ident.Length + 9 &&
                                 aliasName.StartsWith(ident, StringComparison.Ordinal) &&
                                 aliasName.EndsWith("Attribute", StringComparison.Ordinal))) {
                                return true;
                            }
                        }
                    }
                }

                current = current.Parent;
            }

            return false;
        }

        private static ExtractedMorpehFile? ExtractMorpehFile(GeneratorSyntaxContext ctx, CancellationToken ct) {
            ct.ThrowIfCancellationRequested();

            try {
                if (ctx.Node is not CompilationUnitSyntax cu) {
                    return null;
                }

                var candidates = ThreadStaticListCache<TypeDeclarationSyntax>.GetClear();
                var items = ThreadStaticListCache<ExtractedMorpehType>.GetClear();

                try {
                    CollectCandidateTypes(cu.Members, HasAnyUsingAlias(cu.Usings), candidates);
                    if (candidates.Count == 0) {
                        return null;
                    }

                    var semanticModel = ctx.SemanticModel;
                    var compilation = semanticModel.Compilation;

                    compilation.Assembly.GetAttributes();
                    compilation.SourceModule.GetAttributes();

                    var hasGlobalMetadata = false;
                    var hasOptionsOnlyOutput = false;
                    var hasSystems = false;
                    var hasGroups = false;
                    var hasGenericInjections = false;

                    for (int i = 0, length = candidates.Count; i < length; i++) {
                        ct.ThrowIfCancellationRequested();
                        var extracted = ExtractMorpehType(candidates[i], semanticModel, ct);
                        if (extracted == null) {
                            continue;
                        }

                        items.Add(extracted);
                        hasGlobalMetadata |= extracted.HasGlobalMetadata;
                        hasOptionsOnlyOutput |= extracted.HasOptionsOnlyOutput;
                        hasSystems |= extracted.System.HasValue;
                        hasGroups |= extracted.SystemsGroup.HasValue;
                        hasGenericInjections |= extracted.HasGenericInjection;
                    }

                    if (items.Count == 0) {
                        return null;
                    }

                    return new ExtractedMorpehFile(
                        Items: new EquatableArray<ExtractedMorpehType>(items),
                        HasGlobalMetadata: hasGlobalMetadata,
                        HasOptionsOnlyOutput: hasOptionsOnlyOutput,
                        HasSystems: hasSystems,
                        HasGroups: hasGroups,
                        HasGenericInjections: hasGenericInjections);
                } finally {
                    candidates.Clear();
                    items.Clear();
                }
            } catch (Exception e) {
                Logger.LogException(PIPELINE_NAME, nameof(ExtractMorpehFile), e);
                return null;
            }
        }

        private static ExtractedMorpehType? ExtractMorpehType(TypeDeclarationSyntax typeDecl, SemanticModel semanticModel, CancellationToken ct) {
            if (semanticModel.GetDeclaredSymbol(typeDecl, ct) is not INamedTypeSymbol typeSymbol) {
                return null;
            }

            var isStruct = typeDecl is StructDeclarationSyntax;
            var isClass = !isStruct;

            var attributes = typeSymbol.GetAttributes();
            var targetTree = typeDecl.SyntaxTree;
            var targetSpan = typeDecl.Span;

            var componentAttr = default(AttributeData);
            var providerAttr = default(AttributeData);
            var systemAttr = default(AttributeData);
            var initializerAttr = default(AttributeData);
            var groupAttr = default(AttributeData);
            var runnerAttr = default(AttributeData);
            var injectableAttr = default(AttributeData);
            var sysMiddlewareAttr = default(AttributeData);
            var grpMiddlewareAttr = default(AttributeData);
            var genericResolverAttr = default(AttributeData);

            for (int i = 0, length = attributes.Length; i < length; i++) {
                var attr = attributes[i];
                var syntaxRef = attr.ApplicationSyntaxReference;
                if (syntaxRef != null && (syntaxRef.SyntaxTree != targetTree || !targetSpan.Contains(syntaxRef.Span))) {
                    continue;
                }

                var attrClass = attr.AttributeClass;
                if (attrClass == null) {
                    continue;
                }

                var attrName = attrClass.Name;
                var ns = attrClass.ContainingNamespace;

                if (IsMorpehRootNamespace(ns)) {
                    switch (attrName) {
                        case MorpehAttributes.COMPONENT_NAME: {
                            if (isStruct && componentAttr == null) {
                                componentAttr = attr;
                            }
                            break;
                        }
                        case MorpehAttributes.SYSTEM_NAME: {
                            if (systemAttr == null) {
                                systemAttr = attr;
                            }
                            break;
                        }
                        case MorpehAttributes.INITIALIZER_NAME: {
                            if (initializerAttr == null) {
                                initializerAttr = attr;
                            }
                            break;
                        }
                        case MorpehAttributes.SYSTEMS_GROUP_NAME: {
                            if (groupAttr == null) {
                                groupAttr = attr;
                            }
                            break;
                        }
                        case MorpehAttributes.SYSTEMS_GROUP_RUNNER_NAME: {
                            if (isClass && runnerAttr == null) {
                                runnerAttr = attr;
                            }
                            break;
                        }
                        case MorpehAttributes.INJECTABLE_NAME: {
                            if (isClass && injectableAttr == null) {
                                injectableAttr = attr;
                            }
                            break;
                        }
                        case MorpehAttributes.SYSTEM_UPDATE_MIDDLEWARE_NAME: {
                            if (sysMiddlewareAttr == null) {
                                sysMiddlewareAttr = attr;
                            }
                            break;
                        }
                        case MorpehAttributes.SYSTEMS_GROUP_UPDATE_MIDDLEWARE_NAME: {
                            if (grpMiddlewareAttr == null) {
                                grpMiddlewareAttr = attr;
                            }
                            break;
                        }
                        case MorpehAttributes.GENERIC_INJECTION_RESOLVER_NAME: {
                            if (isClass && genericResolverAttr == null) {
                                genericResolverAttr = attr;
                            }
                            break;
                        }
                    }
                } else if (isClass && attrName == MorpehAttributes.MONO_PROVIDER_NAME && IsMorpehProvidersNamespace(ns)) {
                    if (providerAttr == null) {
                        providerAttr = attr;
                    }
                }
            }

            ComponentToGenerate? component = componentAttr != null
                ? ComponentsPipeline.ExtractComponent(typeSymbol, componentAttr)
                : null;

            ProviderToGenerate? provider = providerAttr != null
                ? ComponentsPipeline.ExtractProvider(typeSymbol, providerAttr)
                : null;

            SystemToGenerate? system = systemAttr != null
                ? SystemsPipeline.ExtractSystem(typeSymbol, systemAttr)
                : null;

            InitializerToGenerate? initializer = initializerAttr != null
                ? SystemsPipeline.ExtractInitializer(typeSymbol)
                : null;

            SystemsGroupToGenerate? group = groupAttr != null
                ? GroupPipeline.ExtractSystemsGroup(typeSymbol, groupAttr)
                : null;

            RunnerToGenerate? runner = runnerAttr != null
                ? GroupPipeline.ExtractRunner(typeSymbol, runnerAttr)
                : null;

            InjectionToGenerate? injection = null;
#if MORPEH_SOURCEGEN_INJECTABLE_SCAN_SLOW
            if (isClass) {
                injection = InjectionPipeline.ExtractInjectionSlow(typeSymbol, targetTree, targetSpan);
            }
#else
            if (injectableAttr != null) {
                injection = InjectionPipeline.ExtractInjection(typeSymbol);
            }
#endif

            SystemUpdateMiddleware? sysMiddleware = sysMiddlewareAttr != null
                ? SystemsPipeline.ExtractSystemMiddleware(typeSymbol, sysMiddlewareAttr)
                : null;

            SystemsGroupUpdateMiddleware? grpMiddleware = grpMiddlewareAttr != null
                ? GroupPipeline.ExtractGroupMiddleware(typeSymbol, grpMiddlewareAttr)
                : null;

            GenericResolver? genericResolver = genericResolverAttr != null
                ? InjectionPipeline.ExtractGenericResolver(typeSymbol, genericResolverAttr)
                : null;

            if (!component.HasValue &&
                !provider.HasValue &&
                !system.HasValue &&
                !initializer.HasValue &&
                !group.HasValue &&
                !runner.HasValue &&
                !injection.HasValue &&
                !sysMiddleware.HasValue &&
                !grpMiddleware.HasValue &&
                !genericResolver.HasValue) {
                return null;
            }

            var hasGenericInjection = false;
            if (injection.HasValue) {
                var fields = injection.Value.Fields;

                for (int i = 0, length = fields.Length; i < length; i++) {
                    if (fields[i].UnboundTypeName != null) {
                        hasGenericInjection = true;
                        break;
                    }
                }
            }

            return new ExtractedMorpehType(
                Component: component,
                Provider: provider,
                System: system,
                Initializer: initializer,
                SystemsGroup: group,
                Runner: runner,
                Injection: injection,
                HasGenericInjection: hasGenericInjection,
                SystemMiddleware: sysMiddleware,
                GroupMiddleware: grpMiddleware,
                GenericResolver: genericResolver);
        }

        private static bool IsMorpehRootNamespace(INamespaceSymbol? ns) {
            return ns is {
                Name: "Morpeh",
                ContainingNamespace: {
                    Name: "Scellecs",
                    ContainingNamespace.IsGlobalNamespace: true
                }
            };
        }

        private static bool IsMorpehProvidersNamespace(INamespaceSymbol? ns) {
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

        private static EquatableGenericResolverMap BuildGenericResolvers(ImmutableArray<ExtractedMorpehFile?> files, CancellationToken ct) {
            ct.ThrowIfCancellationRequested();

            var count = 0;

            for (int f = 0, fLen = files.Length; f < fLen; f++) {
                var file = files[f];
                if (file == null) {
                    continue;
                }

                var items = file.Items;

                for (int i = 0, length = items.Length; i < length; i++) {
                    if (items[i].GenericResolver.HasValue) {
                        count++;
                    }
                }
            }

            if (count == 0) {
                return EquatableGenericResolverMap.Empty;
            }

            var builder = ImmutableArray.CreateBuilder<GenericResolver?>(count);

            for (int f = 0, fLen = files.Length; f < fLen; f++) {
                var file = files[f];
                if (file == null) {
                    continue;
                }

                var items = file.Items;

                for (int i = 0, length = items.Length; i < length; i++) {
                    var resolver = items[i].GenericResolver;
                    if (resolver.HasValue) {
                        builder.Add(resolver);
                    }
                }
            }

            return EquatableGenericResolverMap.FromImmutableArray(builder.MoveToImmutable());
        }

        private static AssemblyMorpehMetadata CollectAssemblyMetadata(Compilation compilation, CancellationToken ct) {
            ct.ThrowIfCancellationRequested();

            var resolverAttrSymbol = compilation.GetTypeByMetadataName(MorpehAttributes.GENERIC_INJECTION_RESOLVER_ATTRIBUTE_FULL_NAME);
            var sysMiddlewareAttrSymbol = compilation.GetTypeByMetadataName(MorpehAttributes.SYSTEM_UPDATE_MIDDLEWARE_FULL_NAME);
            var grpMiddlewareAttrSymbol = compilation.GetTypeByMetadataName(MorpehAttributes.SYSTEMS_GROUP_UPDATE_MIDDLEWARE_FULL_NAME);

            if (resolverAttrSymbol == null && sysMiddlewareAttrSymbol == null && grpMiddlewareAttrSymbol == null) {
                return AssemblyMorpehMetadata.Empty;
            }

            var currentResolvers = new List<GenericResolver>();
            var currentSysMiddlewares = new List<SystemUpdateMiddleware>();
            var currentGrpMiddlewares = new List<SystemsGroupUpdateMiddleware>();

            CollectAssemblyMetadataFromSymbol(
                compilation,
                compilation.Assembly,
                resolverAttrSymbol,
                sysMiddlewareAttrSymbol,
                grpMiddlewareAttrSymbol,
                currentResolvers,
                currentSysMiddlewares,
                currentGrpMiddlewares,
                ct);

            var referencedResolvers = new List<GenericResolver>();
            var referencedSysMiddlewares = new List<SystemUpdateMiddleware>();
            var referencedGrpMiddlewares = new List<SystemsGroupUpdateMiddleware>();
            var referencedAssemblies = compilation.SourceModule.ReferencedAssemblySymbols;

            for (int i = 0, length = referencedAssemblies.Length; i < length; i++) {
                ct.ThrowIfCancellationRequested();
                CollectAssemblyMetadataFromSymbol(
                    compilation,
                    referencedAssemblies[i],
                    resolverAttrSymbol,
                    sysMiddlewareAttrSymbol,
                    grpMiddlewareAttrSymbol,
                    referencedResolvers,
                    referencedSysMiddlewares,
                    referencedGrpMiddlewares,
                    ct);
            }

            var mergedResolvers = EquatableGenericResolverMap.Merge(
                EquatableGenericResolverMap.FromList(currentResolvers),
                EquatableGenericResolverMap.FromList(referencedResolvers));

            var mergedSysMiddlewares = MergeSystemMiddlewares(currentSysMiddlewares, referencedSysMiddlewares);
            var mergedGrpMiddlewares = MergeGroupMiddlewares(currentGrpMiddlewares, referencedGrpMiddlewares);

            return new AssemblyMorpehMetadata(mergedResolvers, mergedSysMiddlewares, mergedGrpMiddlewares);
        }

        private static void CollectAssemblyMetadataFromSymbol(
            Compilation compilation,
            IAssemblySymbol assembly,
            INamedTypeSymbol? resolverAttrSymbol,
            INamedTypeSymbol? sysMiddlewareAttrSymbol,
            INamedTypeSymbol? grpMiddlewareAttrSymbol,
            List<GenericResolver> resolvers,
            List<SystemUpdateMiddleware> sysMiddlewares,
            List<SystemsGroupUpdateMiddleware> grpMiddlewares,
            CancellationToken ct) {
            var attributes = assembly.GetAttributes();

            for (int i = 0, length = attributes.Length; i < length; i++) {
                ct.ThrowIfCancellationRequested();

                var attr = attributes[i];
                var attrClass = attr.AttributeClass;
                if (attrClass == null) {
                    continue;
                }

                if (resolverAttrSymbol != null && SymbolEqualityComparer.Default.Equals(attrClass, resolverAttrSymbol)) {
                    var resolver = InjectionPipeline.ExtractAssemblyGenericResolver(compilation, attr);
                    if (resolver.HasValue) {
                        resolvers.Add(resolver.Value);
                    }
                } else if (sysMiddlewareAttrSymbol != null && SymbolEqualityComparer.Default.Equals(attrClass, sysMiddlewareAttrSymbol)) {
                    var mw = SystemsPipeline.ExtractAssemblySystemMiddleware(compilation, attr);
                    if (mw.HasValue) {
                        sysMiddlewares.Add(mw.Value);
                    }
                } else if (grpMiddlewareAttrSymbol != null && SymbolEqualityComparer.Default.Equals(attrClass, grpMiddlewareAttrSymbol)) {
                    var mw = GroupPipeline.ExtractAssemblyGroupMiddleware(compilation, attr);
                    if (mw.HasValue) {
                        grpMiddlewares.Add(mw.Value);
                    }
                }
            }
        }

        private static EquatableArray<SystemUpdateMiddleware> MergeSystemMiddlewares(
            List<SystemUpdateMiddleware> primary,
            List<SystemUpdateMiddleware> fallback) {
            var total = primary.Count + fallback.Count;
            if (total == 0) {
                return default;
            }

            var deduped = new List<SystemUpdateMiddleware>(total);
            var seen = new HashSet<string>(StringComparer.Ordinal);

            for (int i = 0, length = primary.Count; i < length; i++) {
                var mw = primary[i];
                if (seen.Add(mw.FullTypeName)) {
                    deduped.Add(mw);
                }
            }

            for (int i = 0, length = fallback.Count; i < length; i++) {
                var mw = fallback[i];
                if (seen.Add(mw.FullTypeName)) {
                    deduped.Add(mw);
                }
            }

            var raw = deduped.ToArray();
            Array.Sort(raw, static (a, b) => {
                var cmp = a.Priority.CompareTo(b.Priority);
                return cmp != 0 ? cmp : string.CompareOrdinal(a.FullTypeName, b.FullTypeName);
            });

            return new EquatableArray<SystemUpdateMiddleware>(raw);
        }

        private static EquatableArray<SystemsGroupUpdateMiddleware> MergeGroupMiddlewares(
            List<SystemsGroupUpdateMiddleware> primary,
            List<SystemsGroupUpdateMiddleware> fallback) {
            var total = primary.Count + fallback.Count;
            if (total == 0) {
                return default;
            }

            var deduped = new List<SystemsGroupUpdateMiddleware>(total);
            var seen = new HashSet<string>(StringComparer.Ordinal);

            for (int i = 0, length = primary.Count; i < length; i++) {
                var mw = primary[i];
                if (seen.Add(mw.FullTypeName)) {
                    deduped.Add(mw);
                }
            }

            for (int i = 0, length = fallback.Count; i < length; i++) {
                var mw = fallback[i];
                if (seen.Add(mw.FullTypeName)) {
                    deduped.Add(mw);
                }
            }

            var raw = deduped.ToArray();
            Array.Sort(raw, static (a, b) => {
                var cmp = a.Priority.CompareTo(b.Priority);
                return cmp != 0 ? cmp : string.CompareOrdinal(a.FullTypeName, b.FullTypeName);
            });

            return new EquatableArray<SystemsGroupUpdateMiddleware>(raw);
        }

        private readonly record struct AssemblyMorpehMetadata(
            EquatableGenericResolverMap GenericResolvers,
            EquatableArray<SystemUpdateMiddleware> SystemMiddlewares,
            EquatableArray<SystemsGroupUpdateMiddleware> GroupMiddlewares) {
            public static readonly AssemblyMorpehMetadata Empty = new AssemblyMorpehMetadata(EquatableGenericResolverMap.Empty, default, default);
        }

        private sealed record ExtractedMorpehFile(
            EquatableArray<ExtractedMorpehType> Items,
            bool HasGlobalMetadata,
            bool HasOptionsOnlyOutput,
            bool HasSystems,
            bool HasGroups,
            bool HasGenericInjections);

        private sealed record ExtractedMorpehType(
            ComponentToGenerate? Component,
            ProviderToGenerate? Provider,
            SystemToGenerate? System,
            InitializerToGenerate? Initializer,
            SystemsGroupToGenerate? SystemsGroup,
            RunnerToGenerate? Runner,
            InjectionToGenerate? Injection,
            bool HasGenericInjection,
            SystemUpdateMiddleware? SystemMiddleware,
            SystemsGroupUpdateMiddleware? GroupMiddleware,
            GenericResolver? GenericResolver) {

            public bool HasGlobalMetadata =>
                this.SystemMiddleware.HasValue ||
                this.GroupMiddleware.HasValue ||
                this.GenericResolver.HasValue;

            public bool HasOptionsOnlyOutput =>
                this.Component.HasValue ||
                this.Provider.HasValue ||
                this.Initializer.HasValue ||
                this.Runner.HasValue ||
                (this.Injection.HasValue && !this.HasGenericInjection);
        }

        private readonly record struct SystemGenContext(
            PreprocessorOptionsData Options,
            EquatableArray<SystemUpdateMiddleware> Middlewares) {

            public static SystemGenContext Build(
                ImmutableArray<ExtractedMorpehFile?> files,
                EquatableArray<SystemUpdateMiddleware> assemblyMiddlewares,
                PreprocessorOptionsData options,
                CancellationToken ct) {
                ct.ThrowIfCancellationRequested();

                var localCount = 0;

                for (int f = 0, fLen = files.Length; f < fLen; f++) {
                    var file = files[f];
                    if (file == null) {
                        continue;
                    }

                    var items = file.Items;

                    for (int i = 0, length = items.Length; i < length; i++) {
                        if (items[i].SystemMiddleware.HasValue) {
                            localCount++;
                        }
                    }
                }

                if (localCount == 0) {
                    return new SystemGenContext(options, assemblyMiddlewares);
                }

                var localList = new List<SystemUpdateMiddleware>(localCount);

                for (int f = 0, fLen = files.Length; f < fLen; f++) {
                    var file = files[f];
                    if (file == null) {
                        continue;
                    }

                    var items = file.Items;

                    for (int i = 0, length = items.Length; i < length; i++) {
                        var mw = items[i].SystemMiddleware;
                        if (mw.HasValue) {
                            localList.Add(mw.Value);
                        }
                    }
                }

                var assemblyList = new List<SystemUpdateMiddleware>(assemblyMiddlewares.Length);
                for (int i = 0, length = assemblyMiddlewares.Length; i < length; i++) {
                    assemblyList.Add(assemblyMiddlewares[i]);
                }

                return new SystemGenContext(options, MergeSystemMiddlewares(localList, assemblyList));
            }
        }

        private readonly record struct GroupGenContext(
            PreprocessorOptionsData Options,
            EquatableArray<SystemsGroupUpdateMiddleware> Middlewares) {

            public static GroupGenContext Build(
                ImmutableArray<ExtractedMorpehFile?> files,
                EquatableArray<SystemsGroupUpdateMiddleware> assemblyMiddlewares,
                PreprocessorOptionsData options,
                CancellationToken ct) {
                ct.ThrowIfCancellationRequested();

                var localCount = 0;

                for (int f = 0, fLen = files.Length; f < fLen; f++) {
                    var file = files[f];
                    if (file == null) {
                        continue;
                    }

                    var items = file.Items;

                    for (int i = 0, length = items.Length; i < length; i++) {
                        if (items[i].GroupMiddleware.HasValue) {
                            localCount++;
                        }
                    }
                }

                if (localCount == 0) {
                    return new GroupGenContext(options, assemblyMiddlewares);
                }

                var localList = new List<SystemsGroupUpdateMiddleware>(localCount);

                for (int f = 0, fLen = files.Length; f < fLen; f++) {
                    var file = files[f];
                    if (file == null) {
                        continue;
                    }

                    var items = file.Items;

                    for (int i = 0, length = items.Length; i < length; i++) {
                        var mw = items[i].GroupMiddleware;
                        if (mw.HasValue) {
                            localList.Add(mw.Value);
                        }
                    }
                }

                var assemblyList = new List<SystemsGroupUpdateMiddleware>(assemblyMiddlewares.Length);
                for (int i = 0, length = assemblyMiddlewares.Length; i < length; i++) {
                    assemblyList.Add(assemblyMiddlewares[i]);
                }

                return new GroupGenContext(options, MergeGroupMiddlewares(localList, assemblyList));
            }
        }
    }
}
