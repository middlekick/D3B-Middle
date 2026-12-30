using System.Collections.Immutable;
using D3B.Bot.Characters;
using D3B.Bot.Harvesting;
using D3B.Bot.Interactives;
using D3B.Bot.Tests.Runtime;
using D3B.Data.Maps;
using D3B.Data.Packs;
using D3B.Data.Tests;
using D3B.Data.World;

namespace D3B.Bot.Tests.Harvesting;

public sealed class HarvestCircuitsTests : IAsyncDisposable
{
    private const int Forest = 10;
    private const int Grove = 20;

    private readonly TemporaryDirectory _directory = new();
    private readonly TestPlay _play = new();
    private readonly GamePack _pack;
    private readonly HarvestCircuits _circuits;

    public HarvestCircuitsTests()
    {
        // Twelve maps in a line, a zaap on the first: the forest's trees stand alone on every other map, the grove has eight on each of its two last.
        long[] ids = [.. Enumerable.Range(1, 12)];
        (int From, int To)[] links = [.. Enumerable.Range(0, 11).SelectMany(index => new[] { (index, index + 1), (index + 1, index) }).Order()];
        var graph = new WorldGraph(
            ids.Select(id => new WorldVertex(id, 1)).ToArray(),
            links.Select((link, index) => new WorldEdge(link.From, link.To, index, 1)).ToArray(),
            links.Select(link => new WorldTransition(WorldTransitionType.Scroll, 0, 0, WorldTransition.None, ids[link.To], WorldTransition.None, WorldTransition.None)).ToArray(),
            Array.Empty<string>());
        var atlas = new WorldAtlas(
            ids.Select(id => new MapPosition(id, (short)id, 0, id <= 10 ? Forest : Grove, 1, 0, 0)).ToArray(),
            new[] { new SubArea(Forest, 0, 1, 1, SubArea.NoZaap, true, 0, 0, 0, 0), new SubArea(Grove, 0, 1, 1, SubArea.NoZaap, true, 0, 0, 0, 0) },
            new[] { new Area(1, 0, 0) },
            new[] { new Waypoint(1, 1, Forest, true) },
            Array.Empty<int>(),
            Array.Empty<int>());
        var path = _directory.Combine("data-3.pack");

        using (var stream = File.Create(path))
        using (var writer = new PackWriter(stream, new PackInfo { ClientVersion = TestInstall.Version, Fingerprint = "0123456789abcdef", ExtractorVersion = "0.0.0-test" }, 3))
        {
            writer.Add(WorldGraph.EntryName, graph);
            writer.Add(WorldAtlas.EntryName, atlas);

            foreach (var id in ids)
            {
                var trees = id > 10 ? 8 : (int)(id % 2);

                writer.Add(MapData.EntryName(id), new MapData(id, 0, 0, 0, 0, new MapCell[MapData.CellCount], Enumerable.Range(1, trees).Select(tree => new MapInteractive(tree, 300 + tree, TestPlay.TreeGfxId)).ToArray()));
            }

            writer.Complete();
        }

        _pack = GamePack.Open(path);

        var world = new GameWorld(_pack);
        var graphics = new GraphicSkills();

        graphics.Learn(TestPlay.TreeGfxId, [TestPlay.TreeSkillId]);
        _circuits = new HarvestCircuits(world, _play.Tables, new MapStocks(new GameMaps(_pack), _play.Tables, new HarvestSightings(), graphics), new GraphicPlaces(_pack, world), graphics, new Regrowths());
    }

    public async ValueTask DisposeAsync()
    {
        _pack.Dispose();
        await _play.DisposeAsync();
        _directory.Dispose();
    }

    private HarvestCircuitPlan Find(params int[] items)
    {
        return _circuits.Find(items, null, new Dictionary<int, long> { [TestPlay.Ash] = 10 }, DateTimeOffset.UnixEpoch, TestContext.Current.CancellationToken);
    }

    [Fact]
    public void TheLoopGoesWhereAnHourBringsTheMostAndSaysWhatTheNearestMapEachTimeBrought()
    {
        var plan = Find(TestPlay.Ash);

        // The forest holds the ash on more maps, so the automatic place takes it; the grove's sixteen trees stand on two neighbours.
        Assert.Equal([Forest], plan.Former!.SubAreas);
        Assert.Contains(11L, plan.Best!.Maps);
        Assert.Contains(12L, plan.Best.Maps);
        Assert.True(plan.Best.ItemsPerHour > 2 * plan.Former.ItemsPerHour);
        Assert.Equal(10 * plan.Best.Items[TestPlay.Ash], plan.Best.KamasPerHour, 3);
        Assert.Equal((1L, 11 - (int)plan.Best.Maps.Min()), (plan.Best.Zaap!.Value.MapId, 11 - 1 - plan.Best.Zaap.Value.Changes));
    }

    [Fact]
    public void AResourceNoMapIsKnownToGiveAndOneWithoutAPriceAreSaid()
    {
        var plan = Find(TestPlay.Ash, TestPlay.Chestnut);

        Assert.Equal([TestPlay.Chestnut], plan.Unplaced);
        Assert.Equal([TestPlay.Chestnut], plan.Unpriced);

        var none = Find(TestPlay.Chestnut);

        Assert.Null(none.Best);
        Assert.Null(none.Former);
    }

    [Fact]
    public async Task AResourceAboveTheLevelOfTheCharactersProfessionIsLeftOutAndSaid()
    {
        var (_, bot) = await _play.EnterAsync(300);
        var state = bot.State with { Jobs = ImmutableSortedDictionary<int, CharacterJob>.Empty.Add(TestPlay.Lumberjack, new CharacterJob(TestPlay.Lumberjack, 1, 0, 0, 0, [])) };
        var plan = _circuits.Find([TestPlay.Ash, TestPlay.Chestnut], state, new Dictionary<int, long>(), DateTimeOffset.UnixEpoch, TestContext.Current.CancellationToken);

        Assert.Equal([TestPlay.Chestnut], plan.TooHigh);
        Assert.DoesNotContain(TestPlay.Chestnut, plan.Unplaced);
    }

    [Fact]
    public void AReckoningGivesWayToWhatWasPlayedTheLongerItWas()
    {
        Assert.Equal(100, HarvestCircuits.Corrected(100, 0, TimeSpan.Zero));
        Assert.Equal(75, HarvestCircuits.Corrected(100, 12.5, TimeSpan.FromMinutes(15)), 6);
        Assert.Equal(60, HarvestCircuits.Corrected(100, 50, TimeSpan.FromHours(1)), 6);
    }
}
