using D3B.Bot.Harvesting;
using D3B.Bot.Interactives;
using D3B.Bot.Tests.Runtime;

namespace D3B.Bot.Tests.Harvesting;

public sealed class MapStocksTests
{
    [Fact]
    public async Task AMapGivesWhatABotSawElseWhatItsGraphicsForetellAndTheUnknownOnesAreCounted()
    {
        await using var play = new TestPlay();
        var sightings = new HarvestSightings();
        var graphics = new GraphicSkills();
        var stocks = new MapStocks(play.Maps, play.Tables, sightings, graphics);

        // Nothing learned: the map's tree and door could be anything.
        Assert.Equal((0, 2, false), Read(stocks.Of(TestPlay.MapId)));

        graphics.Learn(TestPlay.TreeGfxId, [TestPlay.TreeSkillId]);

        Assert.Equal((1, 1, false), Read(stocks.Of(TestPlay.MapId)));

        // What the server listed takes over, each element counted once, those harvested included.
        sightings.SeenElements(TestPlay.MapId, [new(1, TestPlay.TreeSkillId, TestPlay.Ash, true), new(2, TestPlay.TreeSkillId, TestPlay.Ash, false), new(2, 999, TestPlay.Ash, true)], DateTimeOffset.UnixEpoch);

        Assert.Equal((2, 0, true), Read(stocks.Of(TestPlay.MapId)));
        Assert.Equal(0, stocks.Of(TestPlay.MapId).CountOf(new HashSet<int> { TestPlay.Chestnut }));

        // A map seen giving nothing gives nothing, whatever its graphics.
        sightings.SeenElements(TestPlay.NorthMapId, [], DateTimeOffset.UnixEpoch);

        Assert.Equal((0, 0, true), Read(stocks.Of(TestPlay.NorthMapId)));
        Assert.Equal(MapStock.Empty, stocks.Of(123_456));
    }

    private static (int Ash, int Unknown, bool IsSeen) Read(MapStock stock)
    {
        return (stock.CountOf(new HashSet<int> { TestPlay.Ash }), stock.Unknown, stock.IsSeen);
    }
}
