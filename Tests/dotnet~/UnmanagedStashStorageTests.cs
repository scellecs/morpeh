using Scellecs.Morpeh;
using Scellecs.Morpeh.Collections;
using Xunit.Abstractions;

namespace Tests;

[Collection("Sequential")]
public unsafe class UnmanagedStashStorageTests : IDisposable {
    private readonly World world;

    public UnmanagedStashStorageTests(ITestOutputHelper output) {
        world = World.Create();
        MLogger.SetInstance(new XUnitLogger(output));
    }

    public void Dispose() {
        this.world.Dispose();
    }

    private UnmanagedStash CreateStash(int capacity) {
        return new UnmanagedStash(this.world, ComponentId<IntTest1>.info, typeof(IntTest1), sizeof(int), capacity);
    }

    private static bool TakeSlot(UnmanagedStash stash, int entityId) {
        stash.map.GetOrTakeSlot(entityId, out _, out var resized);
        if (resized) {
            stash.GrowData();
        }

        return resized;
    }

    private static int Fill(UnmanagedStash stash, int firstId) {
        var id = firstId;
        while (!TakeSlot(stash, id)) {
            id++;
        }

        return id + 1;
    }

    [Fact]
    public void NewStorage_IsZeroed() {
        var stash = CreateStash(16);

        Assert.Equal(stash.map.capacity * sizeof(int), stash.data.length);
        for (var i = 0; i < stash.data.length; i++) {
            Assert.Equal(0, stash.data.ptr[i]);
        }

        Assert.Equal(0, *(int*)stash.empty.ptr);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(8)]
    [InlineData(24)]
    [InlineData(4096)]
    public void Storage_IsAlignedForAnyComponent(int elementSize) {
        var stash = new UnmanagedStash(this.world, ComponentId<IntTest1>.info, typeof(IntTest1), elementSize, 16);
        var id = 1;
        for (var i = 0; i < 5; i++) {
            Assert.Equal(0, (long)stash.data.ptr % sizeof(long));
            Assert.Equal(0, (long)stash.empty.ptr % sizeof(long));
            id = Fill(stash, id);
        }
    }

    [Fact]
    public void GrowData_KeepsValuesAndZeroesTheRest() {
        var stash = CreateStash(16);
        var oldCapacity = stash.map.capacity;
        for (var i = 0; i < oldCapacity; i++) {
            ((int*)stash.data.ptr)[i] = i + 1;
        }

        Fill(stash, 1);

        Assert.True(stash.map.capacity > oldCapacity);
        Assert.Equal(stash.map.capacity * sizeof(int), stash.data.length);
        for (var i = 0; i < stash.map.capacity; i++) {
            Assert.Equal(i < oldCapacity ? i + 1 : 0, ((int*)stash.data.ptr)[i]);
        }
    }
}
