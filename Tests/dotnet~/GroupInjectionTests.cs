using Scellecs.Morpeh;
using Xunit.Abstractions;

namespace Tests;

[Collection("Sequential")]
public class GroupInjectionTests : IDisposable {
    private readonly ITestOutputHelper output;
    private readonly World world;
    private readonly InjectionTable injectionTable;

    public GroupInjectionTests(ITestOutputHelper output) {
        this.output = output;
        MLogger.SetInstance(new XUnitLogger(this.output));

        this.world = World.Create();
        this.injectionTable = new InjectionTable();
        this.injectionTable.Register(this.world);
        this.injectionTable.Register(new BasicDisposableClass(), typeof(IDisposable));
    }

    public void Dispose() => this.world.Dispose();

    [Fact]
    public void Group_InjectsFieldsAndProperties() {
        var group = new InjectionTestGroup(this.world, this.injectionTable);
        group.Inject(this.injectionTable);

        Assert.NotNull(this.injectionTable.Get<GroupFieldClass>().Disposable);
        Assert.NotNull(this.injectionTable.Get<GroupPropertyClass>().Disposable);
        Assert.NotNull(this.injectionTable.Get<GroupPropertySystem>().Disposable);
    }

    [Fact]
    public void Group_InjectsWhenOnlyParentIsInjectable() {
        var group = new InjectionTestGroup(this.world, this.injectionTable);
        group.Inject(this.injectionTable);

        Assert.NotNull(this.injectionTable.Get<GroupFieldChildClass>().Disposable);
        Assert.NotNull(this.injectionTable.Get<GroupPropertyChildClass>().Disposable);
    }

    [Fact]
    public void Group_InjectsStashes() {
        var group = new StashInjectionTestGroup(this.world, this.injectionTable);
        group.Inject(this.injectionTable);

        this.injectionTable.Get<StashesOnlyClass>().Validate(this.world);
        this.injectionTable.Get<EmptyChildClass>().Validate(this.world);
        this.injectionTable.Get<StashesBaseClassSystem>().Validate(this.world);
    }

    [Fact]
    public void RunnerWithOwnTable_RegistersWorld() {
        var runner = new StashInjectionTestRunner(this.world);
        runner.Inject();

        Assert.Same(this.world, runner.Table.Get<World>());
        runner.Table.Get<StashesOnlyClass>().Validate(this.world);
    }

    [Fact]
    public void RunnerWithPassedTable_UsesItsWorld() {
        var runner = new StashInjectionTestRunner(this.world, this.injectionTable);
        runner.Inject();

        Assert.Same(this.injectionTable, runner.Table);
        this.injectionTable.Get<StashesOnlyClass>().Validate(this.world);
    }

    [Fact]
    public void RunnerWithPassedTable_DoesNotRegisterWorld() {
        var table = new InjectionTable();
        var runner = new StashInjectionTestRunner(this.world, table);

        Assert.False(table.TryGet<World>(out _));
        Assert.Throws<InvalidOperationException>(() => runner.Inject());
    }
}

[Injectable]
public partial class GroupFieldClass {
    [Injectable]
    private IDisposable disposable;

    public IDisposable Disposable => this.disposable;
}

[Injectable]
public partial class GroupPropertyClass {
    [Injectable]
    public IDisposable Disposable { get; private set; }
}

public class GroupFieldChildClass : GroupFieldClass {
}

public class GroupPropertyChildClass : GroupPropertyClass {
}

[Injectable]
[EcsSystem(alwaysEnabled: true)]
public partial class GroupPropertySystem {
    [Injectable]
    public IDisposable Disposable { get; private set; }

    public void OnUpdate(float deltaTime) {
    }
}

[EcsSystemsGroup]
public partial struct InjectionTestGroup {
    [Register]
    private GroupFieldClass field;

    [Register]
    private GroupPropertyClass property;

    [Register]
    private GroupFieldChildClass fieldChild;

    [Register]
    private GroupPropertyChildClass propertyChild;

    [Register]
    private GroupPropertySystem system;
}

[EcsSystemsGroup]
public partial struct StashInjectionTestGroup {
    [Register]
    private StashesOnlyClass stashesOnly;

    [Register]
    private EmptyChildClass emptyChild;

    [Register]
    private StashesBaseClassSystem system;
}

[EcsSystemsGroup]
public partial struct StashInjectionRunnerGroup {
    [Register]
    private StashesOnlyClass stashesOnly;
}

[EcsSystemsGroupRunner]
public partial class StashInjectionTestRunner {
    private StashInjectionRunnerGroup group;

    public InjectionTable Table => this._injectionTable;
}
