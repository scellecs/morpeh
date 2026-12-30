using Scellecs.Morpeh;
using Xunit.Abstractions;

namespace Tests;

[Collection("Sequential")]
public class StashVariationTests : IDisposable {
    private readonly World world;

    public StashVariationTests(ITestOutputHelper output) {
        MLogger.SetInstance(new XUnitLogger(output));
        this.world = World.Create();
    }

    public void Dispose() => this.world.Dispose();

    [Fact]
    public void UnmanagedFields_UseUnmanagedStash() {
        Assert.IsType<UnmanagedStash<PrimitiveVariation>>(PrimitiveVariation.GetStash(this.world));
        Assert.IsType<UnmanagedStash<EntityVariation>>(EntityVariation.GetStash(this.world));
        Assert.IsType<UnmanagedStash<NestedVariation>>(NestedVariation.GetStash(this.world));
        Assert.IsType<UnmanagedStash<PropertyVariation>>(PropertyVariation.GetStash(this.world));
        Assert.IsType<UnmanagedStash<StaticReferenceVariation>>(StaticReferenceVariation.GetStash(this.world));
        Assert.IsType<UnmanagedStash<GenericUnmanagedVariation<int>>>(GenericUnmanagedVariation<int>.GetStash(this.world));
    }

    [Fact]
    public void ManagedFields_UseRegularStash() {
        Assert.IsType<Stash<StringVariation>>(StringVariation.GetStash(this.world));
        Assert.IsType<Stash<NestedManagedVariation>>(NestedManagedVariation.GetStash(this.world));
        Assert.IsType<DisposableStash<ManagedDisposableVariation>>(ManagedDisposableVariation.GetStash(this.world));
    }

    [Fact]
    public void Disposable_UsesUnmanagedDisposableStash() {
        Assert.IsType<UnmanagedDisposableStash<UnmanagedDisposableVariation>>(UnmanagedDisposableVariation.GetStash(this.world));
        Assert.IsType<UnmanagedDisposableStash<GenericDisposableVariation<int>>>(GenericDisposableVariation<int>.GetStash(this.world));

        var entity = this.world.CreateEntity();
        var stash = GlobalNamespaceUnmanagedDisposable.GetStash(this.world);
        stash.Set(entity, new GlobalNamespaceUnmanagedDisposable { value = 3 });
        stash.RemoveAll();
        Assert.Equal(3, GlobalNamespaceUnmanagedDisposable.lastDisposed);
    }

    [Fact]
    public void GenericWithoutUnmanagedConstraint_UsesRegularStash() {
        Assert.IsType<Stash<GenericStructVariation<int>>>(GenericStructVariation<int>.GetStash(this.world));
    }

    [Fact]
    public void Empty_UsesTagStash() {
        Assert.IsType<TagStash>(TagTest1.GetStash(this.world));
    }

    [Fact]
    public void ForceVariation_WinsOverFields() {
        Assert.IsType<Stash<ForcedDataVariation>>(ForcedDataVariation.GetStash(this.world));
        Assert.IsType<UnmanagedStash<ForcedUnmanagedVariation>>(ForcedUnmanagedVariation.GetStash(this.world));
    }

    [Fact]
    public void IncludeStash_UsesTheSameVariation() {
        var injectionTable = new InjectionTable();
        injectionTable.Register(this.world);

        injectionTable.New<AllVariationsClass>().Validate(this.world);
    }
}

[EcsComponent]
public partial struct PrimitiveVariation {
    public int number;
    public float real;
    public bool flag;
    public DayOfWeek day;
}

[EcsComponent]
public partial struct EntityVariation {
    public Entity entity;
}

public struct UnmanagedPart {
    public Entity entity;
    public long number;
}

public struct ManagedPart {
    public int number;
    public string text;
}

[EcsComponent]
public partial struct NestedVariation {
    public UnmanagedPart part;
}

[EcsComponent]
public partial struct NestedManagedVariation {
    public ManagedPart part;
}

[EcsComponent]
public partial struct PropertyVariation {
    public int Number { get; set; }
}

[EcsComponent]
public partial struct StaticReferenceVariation {
    public static string? shared;
    public int number;
}

[EcsComponent]
public partial struct StringVariation {
    public string text;
}

[EcsComponent]
public partial struct ManagedDisposableVariation {
    public string text;

    public void Dispose() {
    }
}

[EcsComponent]
public partial struct UnmanagedDisposableVariation {
    public int number;

    public void Dispose() {
    }
}

[EcsComponent]
public partial struct GenericUnmanagedVariation<T> where T : unmanaged {
    public T value;
}

[EcsComponent]
public partial struct GenericStructVariation<T> where T : struct {
    public T value;
}

[EcsComponent]
public partial struct GenericDisposableVariation<T> where T : unmanaged {
    public T value;

    public void Dispose() {
    }
}

[EcsComponent(forceVariation: StashVariation.Data)]
public partial struct ForcedDataVariation {
    public int number;
}

[EcsComponent(forceVariation: StashVariation.UnmanagedData)]
public partial struct ForcedUnmanagedVariation {
}

[Injectable]
[IncludeStash(typeof(PrimitiveVariation))]
[IncludeStash(typeof(StringVariation))]
[IncludeStash(typeof(UnmanagedDisposableVariation))]
[IncludeStash(typeof(GenericUnmanagedVariation<int>), "_genericUnmanaged")]
[IncludeStash(typeof(GenericStructVariation<int>), "_genericStruct")]
[IncludeStash(typeof(ForcedDataVariation))]
public partial class AllVariationsClass {
    public void Validate(World world) {
        Assert.Same(world.GetUnmanagedStash<PrimitiveVariation>(), this._primitiveVariation);
        Assert.Same(world.GetStash<StringVariation>(), this._stringVariation);
        Assert.Same(world.GetUnmanagedDisposableStash<UnmanagedDisposableVariation>(), this._unmanagedDisposableVariation);
        Assert.Same(world.GetUnmanagedStash<GenericUnmanagedVariation<int>>(), this._genericUnmanaged);
        Assert.Same(world.GetStash<GenericStructVariation<int>>(), this._genericStruct);
        Assert.Same(world.GetStash<ForcedDataVariation>(), this._forcedDataVariation);
    }
}
