using System.Reflection;
using Scellecs.Morpeh;
using Xunit.Abstractions;

namespace Tests;

[Collection("Sequential")]
public class StashInjectionTests : IDisposable {
    private readonly ITestOutputHelper output;
    private readonly World world;
    private readonly InjectionTable injectionTable;

    public StashInjectionTests(ITestOutputHelper output) {
        this.output = output;
        MLogger.SetInstance(new XUnitLogger(this.output));

        this.world = World.Create();
        this.injectionTable = new InjectionTable();
        this.injectionTable.Register(this.world);
        this.injectionTable.Register(new BasicDisposableClass(), typeof(IDisposable));
    }

    public void Dispose() => this.world.Dispose();

    [Fact]
    public void StashesOnly_AreInjected() => this.injectionTable.New<StashesOnlyClass>().Validate(this.world);

    [Fact]
    public void StashesWithFields_AreInjected() => this.injectionTable.New<StashesWithFieldsClass>().Validate(this.world);

    [Fact]
    public void StashesWithGenericResolver_AreInjected() {
        this.injectionTable.Register(new AssemblyGenericBoxResolver());
        this.injectionTable.New<StashesWithGenericResolverClass>().Validate(this.world);
    }

    [Fact]
    public void AttributesOnDifferentParts_AreInjectedOnce() => this.injectionTable.New<StashesInPartsClass>().Validate(this.world);

    [Fact]
    public void WorldField_DoesNotConflict() => this.injectionTable.New<StashesWithWorldFieldClass>().Validate(this.world);

    [Fact]
    public void ForeignSystemAttribute_IsIgnored() => this.injectionTable.New<ForeignAttributeClass>().Validate(this.world);

    [Fact]
    public void MissingWorld_Throws() => Assert.Throws<InvalidOperationException>(() => new InjectionTable().New<StashesOnlyClass>());

    [Fact]
    public void System_TakesStashesFromConstructor() {
        var system = new StashesInPartsSystem(this.world);

        Assert.IsNotAssignableFrom<IInjectable>(system);
        system.Validate(this.world);
    }

    [Fact]
    public void Child_InjectsParentStashes() => this.injectionTable.New<StashesChildClass>().Validate(this.world);

    [Fact]
    public void ChildWithSameStash_InjectsBoth() => this.injectionTable.New<StashesSameChildClass>().Validate(this.world);

    [Fact]
    public void ChildWithFields_InjectsParentStashes() => this.injectionTable.New<FieldsChildClass>().Validate(this.world);

    [Fact]
    public void ChildWithoutInjections_InjectsParentStashes() => this.injectionTable.New<EmptyChildClass>().Validate(this.world);

    [Fact]
    public void FieldAccess_FollowsComponentAccess() {
        Assert.True(GetField<FieldAccessClass>("_intTest1").IsFamily);
        Assert.True(GetField<FieldAccessClass>("_internalTest").IsFamilyAndAssembly);
        Assert.True(GetField<FieldAccessClass>("_nestedInInternalTest").IsFamilyAndAssembly);
        Assert.True(GetField<FieldAccessClass>("_genericTest_InternalTest").IsFamilyAndAssembly);
        Assert.True(GetField<FieldAccessClass>("_nestedPrivateTest").IsPrivate);
        Assert.True(GetField<FieldAccessClass>("_nestedGenericTest_NestedPrivateTest").IsPrivate);
        Assert.True(GetField<SealedFieldAccessClass>("_intTest1").IsPrivate);
        Assert.True(GetField<StashesInPartsSystem>("_intTest1").IsPrivate);
    }

    private static FieldInfo GetField<T>(string name) => typeof(T).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!;
}

[Injectable]
[IncludeStash(typeof(TagTest1))]
[IncludeStash(typeof(IntTest1))]
[IncludeStash(typeof(IntTest2), "customName")]
public partial class StashesOnlyClass {
    public void Validate(World world) {
        Assert.Same(TagTest1.GetStash(world), this._tagTest1);
        Assert.Same(IntTest1.GetStash(world), this._intTest1);
        Assert.Same(IntTest2.GetStash(world), this.customName);
    }
}

[Injectable]
[IncludeStash(typeof(IntTest1))]
public partial class StashesWithFieldsClass {
    [Injectable]
    private IDisposable disposable;

    public void Validate(World world) {
        Assert.NotNull(this.disposable);
        Assert.Same(IntTest1.GetStash(world), this._intTest1);
    }
}

public static class Foreign {
    public class EcsSystemAttribute : Attribute {
    }
}

[Foreign.EcsSystem]
[Injectable]
[IncludeStash(typeof(IntTest1))]
public partial class ForeignAttributeClass {
    public void Validate(World world) => Assert.Same(IntTest1.GetStash(world), this._intTest1);
}

[Injectable]
[IncludeStash(typeof(IntTest1))]
public partial class StashesWithGenericResolverClass {
    [Injectable]
    private AssemblyGenericBox<int> assemblyBox;

    public void Validate(World world) {
        Assert.NotNull(this.assemblyBox);
        Assert.Same(IntTest1.GetStash(world), this._intTest1);
    }
}

[IncludeStash(typeof(IntTest1))]
public partial class StashesInPartsClass {
    public void Validate(World world) {
        Assert.NotNull(this.disposable);
        Assert.Same(IntTest1.GetStash(world), this._intTest1);
        Assert.Same(IntTest2.GetStash(world), this._intTest2);
    }
}

[IncludeStash(typeof(IntTest2))]
public partial class StashesInPartsClass {
}

[Injectable]
public partial class StashesInPartsClass {
    [Injectable]
    private IDisposable disposable;
}

[Injectable]
[IncludeStash(typeof(IntTest1))]
public partial class StashesWithWorldFieldClass {
    [Injectable]
    private World world;

    public void Validate(World expected) {
        Assert.Same(expected, this.world);
        Assert.Same(IntTest1.GetStash(expected), this._intTest1);
    }
}

[EcsSystem(alwaysEnabled: true)]
public partial class StashesInPartsSystem {
    public void OnUpdate(float deltaTime) {
    }

    public void Validate(World world) {
        Assert.Same(IntTest1.GetStash(world), this._intTest1);
    }
}

[IncludeStash(typeof(IntTest1))]
public partial class StashesInPartsSystem {
}

[Injectable]
[IncludeStash(typeof(IntTest1))]
public partial class StashesParentClass {
    public void ValidateParent(World world) => Assert.Same(IntTest1.GetStash(world), this._intTest1);
}

[Injectable]
[IncludeStash(typeof(IntTest2))]
public partial class StashesChildClass : StashesParentClass {
    public void Validate(World world) {
        this.ValidateParent(world);
        Assert.Same(IntTest1.GetStash(world), this._intTest1);
        Assert.Same(IntTest2.GetStash(world), this._intTest2);
    }
}

[Injectable]
[IncludeStash(typeof(IntTest1))]
public partial class StashesSameChildClass : StashesParentClass {
    public void Validate(World world) {
        this.ValidateParent(world);
        Assert.Same(IntTest1.GetStash(world), this._intTest1);
    }
}

[Injectable]
public partial class FieldsChildClass : StashesParentClass {
    [Injectable]
    private IDisposable disposable;

    public void Validate(World world) {
        this.ValidateParent(world);
        Assert.NotNull(this.disposable);
    }
}

public class EmptyChildClass : StashesParentClass {
    public void Validate(World world) => this.ValidateParent(world);
}

[EcsSystem(alwaysEnabled: true)]
[IncludeStash(typeof(IntTest2))]
public partial class StashesBaseClassSystem : StashesParentClass {
    public void OnUpdate(float deltaTime) {
    }

    public void Validate(World world) {
        this.ValidateParent(world);
        Assert.Same(IntTest2.GetStash(world), this._intTest2);
    }
}

[EcsComponent]
internal partial struct InternalTest {
    public int value;
}

[EcsComponent]
public partial struct GenericTest<T> where T : struct {
    public T value;
}

internal partial class InternalOwner {
    [EcsComponent]
    public partial struct NestedGenericTest<T> where T : struct {
        public T value;
    }

    [EcsComponent]
    public partial struct NestedInInternalTest {
        public int value;
    }
}

[Injectable]
[IncludeStash(typeof(IntTest1))]
[IncludeStash(typeof(InternalTest))]
[IncludeStash(typeof(InternalOwner.NestedInInternalTest))]
[IncludeStash(typeof(GenericTest<InternalTest>))]
[IncludeStash(typeof(NestedPrivateTest))]
[IncludeStash(typeof(InternalOwner.NestedGenericTest<NestedPrivateTest>))]
public partial class FieldAccessClass {
    [EcsComponent]
    private partial struct NestedPrivateTest {
        public int value;
    }
}

[Injectable]
[IncludeStash(typeof(IntTest1))]
public sealed partial class SealedFieldAccessClass {
}
