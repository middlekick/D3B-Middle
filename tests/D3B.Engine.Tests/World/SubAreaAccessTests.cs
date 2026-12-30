using D3B.Data.World;
using D3B.Engine.Criteria;
using D3B.Engine.World;

namespace D3B.Engine.Tests.World;

public sealed class SubAreaAccessTests
{
    private const int East = 0;
    private const int Mine = 200;
    private const int Cave = 201;
    private const int Dungeon = 202;

    [Fact]
    public void ASubAreaIsReachedFromAZaapOrAnNpcsWayAndOneNoWayLeadsToSaysSo()
    {
        // The zaap is on 1, the mine under 2; the cave is left by a door and entered by none; the graph lacks the dungeon.
        var graph = new TestWorld().Scroll(1, 2, East).MapAction(2, 3, 10).MapAction(4, 1, 10).Graph();
        MapPosition[] positions =
        [
            new(1, 0, 0, TestWorld.SubAreaId, 1, 0, 0),
            new(2, 1, 0, TestWorld.SubAreaId, 1, 0, 0),
            new(3, 1, 0, Mine, -1, 0, 0),
            new(4, 2, 0, Cave, -1, 0, 0),
            new(5, 3, 0, Dungeon, -1, 0, 0),
        ];
        SubArea[] subAreas = [.. new[] { TestWorld.SubAreaId, Mine, Cave, Dungeon }.Select(id => new SubArea(id, 0, 1, 10, SubArea.NoZaap, true, 0, 0, 0, 0))];
        var atlas = new WorldAtlas(positions, subAreas, new[] { new Area(1, 0, 0) }, new[] { new Waypoint(1, 1, TestWorld.SubAreaId, true) }, Array.Empty<int>(), Array.Empty<int>());
        var access = new SubAreaAccess(new WorldPathfinder(graph, atlas));

        Assert.Equal(SubAreaAccessKind.Reached, access.Of(TestWorld.SubAreaId));
        Assert.Equal(SubAreaAccessKind.Reached, access.Of(Mine));
        Assert.Equal(SubAreaAccessKind.NoWay, access.Of(Cave));
        Assert.Equal(SubAreaAccessKind.OutOfGraph, access.Of(Dungeon));
        Assert.Equal(1, access.InsidesOf(Mine));
        Assert.True(access.Reaches(3));
        Assert.False(access.Reaches(4));
    }

    [Fact]
    public void TheMapsAroundOneAreCountedByTheirChangesOneWayDoorsIncluded()
    {
        var world = new TestWorld().Scroll(1, 2, East).Scroll(2, 3, East).Scroll(3, 4, East).Scroll(5, 1, East).Pathfinder();
        var rules = new WorldPathRules { Facts = new CriterionFacts { Level = 50, Subscribed = true } };

        Assert.Equal(new Dictionary<long, int> { [1] = 0, [2] = 1, [3] = 2 }, world.Around(1, 2, rules));
        Assert.Empty(world.Around(99, 2, rules));
    }
}
