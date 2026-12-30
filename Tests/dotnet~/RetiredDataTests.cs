using Scellecs.Morpeh;
using Xunit.Abstractions;

namespace Tests;

[Collection("Sequential")]
public class RetiredDataTests : IDisposable {
    private readonly World world;

    public RetiredDataTests(ITestOutputHelper output) {
        MLogger.SetInstance(new XUnitLogger(output));
        this.world = World.Create();
    }

    public void Dispose() {
        if (!this.world.IsDisposed) {
            this.world.Dispose();
        }
    }

    private static void GrowOnce(World world, UnmanagedStash<UnmanagedTest1> stash) {
        var capacity = stash.map.capacity;
        while (stash.map.capacity == capacity) {
            stash.Add(world.CreateEntity());
        }
    }

    [Fact]
    public void Growth_KeepsOldDataUntilFreeRetiredData() {
        var stash = UnmanagedTest1.GetStash(this.world);
        var first = this.world.CreateEntity();
        ref var stale = ref stash.Add(first);
        stale.value = 1;

        GrowOnce(this.world, stash);

        Assert.Equal(1, this.world.retiredDataCount);
        Assert.Equal(1, stale.value);

        stale.value = 2;
        Assert.Equal(1, stash.Get(first).value);

        this.world.FreeRetiredData();
        Assert.Equal(0, this.world.retiredDataCount);
    }

    [Fact]
    public void Commit_DoesNotFreeRetiredData() {
        var stash = UnmanagedTest1.GetStash(this.world);
        GrowOnce(this.world, stash);

        this.world.Commit();

        Assert.Equal(1, this.world.retiredDataCount);
    }

    [Fact]
    public void Growth_FreedOnWorldDispose() {
        var stash = UnmanagedTest1.GetStash(this.world);
        GrowOnce(this.world, stash);
        Assert.Equal(1, this.world.retiredDataCount);

        this.world.Dispose();

        Assert.Null(this.world.retiredData);
    }

    [Fact]
    public void FreeRetiredData_WithEmptyList_DoesNothing() {
        this.world.FreeRetiredData();
        Assert.Equal(0, this.world.retiredDataCount);
    }

    [Fact]
    public void DisposableGrowth_RetiresOldData() {
        var stash = UnmanagedDisposableTest2.GetStash(this.world);
        var capacity = stash.map.capacity;
        while (stash.map.capacity == capacity) {
            stash.Add(this.world.CreateEntity());
        }

        Assert.Equal(1, this.world.retiredDataCount);

        this.world.FreeRetiredData();
        Assert.Equal(0, this.world.retiredDataCount);
    }

    [Fact]
    public void Runner_CallUpdate_FreesAfterGroups() {
        var runner = new RetiredDataTestRunner(this.world);
        runner.Inject();
        runner.OnAwake();

        RetiredDataGrowSystem.retiredDuringUpdate = 0;
        runner.CallUpdate(0f);

        Assert.True(RetiredDataGrowSystem.retiredDuringUpdate > 0);
        Assert.Equal(0, this.world.retiredDataCount);

        runner.Dispose();
    }
}

[EcsSystem(alwaysEnabled: true)]
[IncludeStash(typeof(UnmanagedTest1))]
public partial class RetiredDataGrowSystem {
    public static int retiredDuringUpdate;

    public void OnUpdate(float deltaTime) {
        var capacity = this._unmanagedTest1.map.capacity;
        while (this._unmanagedTest1.map.capacity == capacity) {
            this._unmanagedTest1.Add(this.World.CreateEntity());
        }

        retiredDuringUpdate = this.World.retiredDataCount;
    }
}

[EcsSystemsGroup]
public partial struct RetiredDataTestGroup {
    private RetiredDataGrowSystem system;
}

[EcsSystemsGroupRunner]
public partial class RetiredDataTestRunner {
    private RetiredDataTestGroup group;
}
