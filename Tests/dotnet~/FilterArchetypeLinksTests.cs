using Scellecs.Morpeh;
using Xunit.Abstractions;

namespace Tests;

[Collection("Sequential")]
public class FilterArchetypeLinksTests : IDisposable {
    private readonly World world;
    private readonly TagStash[] stashes;
    private readonly List<Filter> filters = new List<Filter>();

    public FilterArchetypeLinksTests(ITestOutputHelper output) {
        MLogger.SetInstance(new XUnitLogger(output));

        this.world = World.Create();
        this.stashes = new[] {
            TagTest1.GetStash(this.world), TagTest2.GetStash(this.world), TagTest3.GetStash(this.world), TagTest4.GetStash(this.world),
            TagTest5.GetStash(this.world), TagTest6.GetStash(this.world), TagTest7.GetStash(this.world), TagTest8.GetStash(this.world),
        };
    }

    public void Dispose() {
        this.world.Dispose();
    }

    private void CreateFilters() {
        this.filters.Add(this.world.Filter.With<TagTest1>().Build());
        this.filters.Add(this.world.Filter.With<TagTest2>().Build());
        this.filters.Add(this.world.Filter.With<TagTest1>().With<TagTest2>().Build());
        this.filters.Add(this.world.Filter.With<TagTest3>().Without<TagTest4>().Build());
        this.filters.Add(this.world.Filter.With<TagTest5>().With<TagTest6>().Without<TagTest7>().Without<TagTest8>().Build());
        this.filters.Add(this.world.Filter.With<TagTest8>().Without<TagTest1>().Build());
    }

    private void AssertLinks(HashSet<Entity> alive) {
        foreach (var filter in this.filters) {
            var entities = 0;

            for (var i = 0; i < filter.archetypes.Length; i++) {
                var archetype = filter.archetypes[i];
                if (i >= filter.archetypesLength) {
                    Assert.Null(archetype);
                    continue;
                }

                Assert.True(filter.ArchetypeMatches(archetype));
                Assert.True(archetype.filtersMap.TryGetIndex(filter.id, out var slotIndex));
                Assert.Same(filter, archetype.filters[slotIndex]);
                Assert.Equal(i, archetype.filterSlots[slotIndex]);
                entities += archetype.length;
            }

            var expected = 0;
            foreach (var entity in alive) {
                var matches = filter.ArchetypeMatches(this.world.entities[entity.Id].currentArchetype);
                Assert.Equal(matches, filter.Has(entity));
                expected += matches ? 1 : 0;
            }

            Assert.Equal(expected, entities);
        }

        foreach (var archetype in this.world.archetypes) {
            var matching = 0;
            foreach (var filter in this.filters) {
                matching += filter.ArchetypeMatches(archetype) ? 1 : 0;
            }

            Assert.Equal(matching, archetype.filtersMap.length);
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void RandomChanges_KeepBothSidesConsistent(int seed) {
        var random = new Random(seed);
        var alive = new HashSet<Entity>();
        this.CreateFilters();

        for (var step = 0; step < 100; step++) {
            for (var change = random.Next(1, 40); change > 0; change--) {
                if (alive.Count < 10 || random.Next(6) == 0) {
                    var created = this.world.CreateEntity();
                    this.stashes[random.Next(this.stashes.Length)].Set(created);
                    alive.Add(created);
                    continue;
                }

                var entity = alive.ElementAt(random.Next(alive.Count));
                if (random.Next(12) == 0) {
                    this.world.RemoveEntity(entity);
                    alive.Remove(entity);
                    continue;
                }

                var stash = this.stashes[random.Next(this.stashes.Length)];
                if (stash.Has(entity)) {
                    stash.Remove(entity);
                } else {
                    stash.Set(entity);
                }
            }

            this.world.Commit();
            alive.RemoveWhere(x => this.world.IsDisposed(x));

            if (step % 20 == 19) {
                var index = random.Next(this.filters.Count);
                this.filters[index].Dispose();
                this.filters.RemoveAt(index);
                this.AssertLinks(alive);

                foreach (var filter in this.filters) {
                    filter.Dispose();
                }
                this.filters.Clear();
                this.CreateFilters();
            }

            this.AssertLinks(alive);
        }
    }

    [Fact]
    public void EmptyFilter_HasNoArchetypesArray() {
        var filter = this.world.Filter.With<TagTest1>().Build();

        Assert.Empty(filter.archetypes);
        Assert.False(filter.Has(this.world.CreateEntity()));
    }
}
