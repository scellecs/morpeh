namespace SourceGenerators.Fiddle;

using Components;
using Scellecs.Morpeh;
using Test.Namespace;

[Injectable]
[IncludeStash(typeof(DataComponent))]
[IncludeStash(typeof(TagComponent))]
[IncludeStash(typeof(DisposableComponent))]
[IncludeStash(typeof(GlobalNamespaceComponent), fieldName: "_globalTest")]
public partial class IncludeStashClass {
    [Injectable]
    private IDisposable _disposable;

    public bool Has(Entity entity) => this._dataComponent.Has(entity) || this._tagComponent.Has(entity) || this._disposableComponent.Has(entity) || this._globalTest.Has(entity);
}

[Injectable]
[IncludeStash(typeof(GenericComponent<int>))]
public sealed partial class IncludeStashChildClass : IncludeStashClass {
    public bool HasAny(Entity entity) => this._dataComponent.Has(entity) || this._genericComponent_Int32.Has(entity);
}
