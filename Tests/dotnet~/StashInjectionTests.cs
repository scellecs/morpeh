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
        Assert.True(GetPropertyGetter<FieldAccessClass>("_intTest1").IsFamily);
        Assert.True(GetPropertyGetter<FieldAccessClass>("_internalTest").IsFamilyAndAssembly);
        Assert.True(GetPropertyGetter<FieldAccessClass>("_nestedInInternalTest").IsFamilyAndAssembly);
        Assert.True(GetPropertyGetter<FieldAccessClass>("_genericTest_InternalTest").IsFamilyAndAssembly);
        Assert.True(GetPropertyGetter<FieldAccessClass>("_nestedPrivateTest").IsPrivate);
        Assert.True(GetPropertyGetter<FieldAccessClass>("_nestedGenericTest_NestedPrivateTest").IsPrivate);
        Assert.True(GetPropertyGetter<SealedFieldAccessClass>("_intTest1").IsPrivate);
        Assert.True(GetPropertyGetter<StashesInPartsSystem>("_intTest1").IsPrivate);

        Assert.True(GetField<EagerFieldAccessClass>("_intTest1").IsFamily);
        Assert.True(GetField<EagerFieldAccessClass>("_internalTest").IsFamilyAndAssembly);
        Assert.True(GetField<EagerFieldAccessClass>("_nestedPrivateTest").IsPrivate);
        Assert.True(GetField<SealedEagerFieldAccessClass>("_intTest1").IsPrivate);
    }

    [Fact]
    public void LazyStash_IsDefault_AndInitializesOnFirstAccess() {
        var injectable = this.injectionTable.New<LazyAndEagerClass>();
        var system = new LazyAndEagerSystem(this.world);
        var initializer = new LazyAndEagerInitializer(this.world);

        Assert.Null(this.world.GetExistingStash(ComponentId<IntTest1>.id));
        Assert.NotNull(this.world.GetExistingStash(ComponentId<IntTest2>.id));
        Assert.NotNull(this.world.GetExistingStash(ComponentId<TagTest1>.id));

        Assert.Null(GetField<LazyAndEagerClass>("__backingField_intTest1").GetValue(injectable));
        Assert.Null(GetField<LazyAndEagerSystem>("__backingField_intTest1").GetValue(system));
        Assert.Null(GetField<LazyAndEagerInitializer>("__backingField_intTest1").GetValue(initializer));

        injectable.Validate(this.world);
        system.Validate(this.world);
        initializer.Validate(this.world);

        Assert.NotNull(this.world.GetExistingStash(ComponentId<IntTest1>.id));
        Assert.Same(IntTest1.GetStash(this.world), GetField<LazyAndEagerClass>("__backingField_intTest1").GetValue(injectable));
        Assert.Same(IntTest1.GetStash(this.world), GetField<LazyAndEagerSystem>("__backingField_intTest1").GetValue(system));
        Assert.Same(IntTest1.GetStash(this.world), GetField<LazyAndEagerInitializer>("__backingField_intTest1").GetValue(initializer));
    }

    [Fact]
    public void EagerOnly_DoesNotEmitStashWorldField_AndIsReadonlyOnSystems() {
        Assert.Null(typeof(EagerOnlyInjectableClass).GetField("__stashWorld", BindingFlags.Instance | BindingFlags.NonPublic));
        Assert.NotNull(typeof(StashesOnlyClass).GetField("__stashWorld", BindingFlags.Instance | BindingFlags.NonPublic));
        Assert.True(GetField<LazyAndEagerSystem>("_intTest2").IsInitOnly);
        Assert.True(GetField<LazyAndEagerInitializer>("_intTest2").IsInitOnly);

        var instance = this.injectionTable.New<EagerOnlyInjectableClass>();
        Assert.NotNull(this.world.GetExistingStash(ComponentId<IntTest1>.id));
        instance.Validate(this.world);
    }

    [Fact]
    public void InliningAttributes_AreAppliedToLazyGetterAndGetStash() {
        var getter = GetPropertyGetter<LazyAndEagerSystem>("_intTest1");
        Assert.True((getter.MethodImplementationFlags & MethodImplAttributes.AggressiveInlining) != 0);

        var getStash = typeof(IntTest1).GetMethod(nameof(IntTest1.GetStash), BindingFlags.Public | BindingFlags.Static)!;
        Assert.True((getStash.MethodImplementationFlags & MethodImplAttributes.NoInlining) != 0);
    }

    private static FieldInfo GetField<T>(string name) => typeof(T).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!;

    private static MethodInfo GetPropertyGetter<T>(string name) => typeof(T).GetProperty(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetGetMethod(nonPublic: true)!;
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

[Injectable]
[IncludeStash(typeof(IntTest1), lazy: false)]
[IncludeStash(typeof(InternalTest), lazy: false)]
[IncludeStash(typeof(NestedPrivateTest), lazy: false)]
public partial class EagerFieldAccessClass {
    [EcsComponent]
    private partial struct NestedPrivateTest {
        public int value;
    }
}

[Injectable]
[IncludeStash(typeof(IntTest1), lazy: false)]
public sealed partial class SealedEagerFieldAccessClass {
}

[Injectable]
[IncludeStash(typeof(IntTest1), lazy: false)]
public partial class EagerOnlyInjectableClass {
    public void Validate(World world) => Assert.Same(IntTest1.GetStash(world), this._intTest1);
}

[Injectable]
[IncludeStash(typeof(IntTest1))]
[IncludeStash(typeof(IntTest2), lazy: false)]
[IncludeStash(typeof(TagTest1), "_eagerTag", false)]
public partial class LazyAndEagerClass {
    public void Validate(World world) {
        Assert.Same(IntTest1.GetStash(world), this._intTest1);
        Assert.Same(IntTest2.GetStash(world), this._intTest2);
        Assert.Same(TagTest1.GetStash(world), this._eagerTag);
    }
}

[EcsSystem(alwaysEnabled: true)]
[IncludeStash(typeof(IntTest1))]
[IncludeStash(typeof(IntTest2), lazy: false)]
[IncludeStash(typeof(TagTest1), "_eagerTag", false)]
public partial class LazyAndEagerSystem {
    public void OnUpdate(float deltaTime) {
    }

    public void Validate(World world) {
        Assert.Same(IntTest1.GetStash(world), this._intTest1);
        Assert.Same(IntTest2.GetStash(world), this._intTest2);
        Assert.Same(TagTest1.GetStash(world), this._eagerTag);
    }
}

[EcsInitializer]
[IncludeStash(typeof(IntTest1))]
[IncludeStash(typeof(IntTest2), lazy: false)]
[IncludeStash(typeof(TagTest1), "_eagerTag", false)]
public partial class LazyAndEagerInitializer {
    public void Validate(World world) {
        Assert.Same(IntTest1.GetStash(world), this._intTest1);
        Assert.Same(IntTest2.GetStash(world), this._intTest2);
        Assert.Same(TagTest1.GetStash(world), this._eagerTag);
    }
}
