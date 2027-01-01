using System.Collections.Frozen;
using D3B.App.ViewModels.Prices;
using D3B.Bot.Prices;
using D3B.Storage.Runs;

namespace D3B.App.Tests.ViewModels.Prices;

/// <summary>What a place brought an hour, and how far it can be believed (D779 to D781).</summary>
public sealed class ZoneFiguresTests
{
    private const int Ash = 303;

    private static readonly DateTimeOffset _now = new(2026, 12, 29, 20, 0, 0, TimeSpan.Zero);

    private static ZoneTrust TrustOf(params (double Hours, double Net)[] sessions)
    {
        return ZoneFigures.TrustOf(TimeSpan.FromHours(sessions.Sum(session => session.Hours)), [.. sessions.Select(session => (TimeSpan.FromHours(session.Hours), session.Net))]);
    }

    [Fact]
    public void AnHourIsWorthWhatCameInLessWhatItCost()
    {
        var prices = new PriceBook();
        var first = new RunRecord { StartedAt = _now, LastAt = _now.AddHours(1), Kamas = 1_000, Received = 200, Costs = 300, Experience = 50_000, FightsWon = 9, FightsLost = 1, Items = new() { [Ash] = 30 }, Times = new() { [(int)RunPhase.Fight] = 600, [(int)RunPhase.Travel] = 3_000 }, Jobs = [new RunJob(2, 1, 2, 80)] };
        var second = new RunRecord { StartedAt = _now.AddDays(1), LastAt = _now.AddDays(1).AddHours(1), Kamas = 800, Items = new() { [Ash] = 10 }, FightsWon = 90 };

        prices.Learn(new DateOnly(2026, 12, 29), new Dictionary<int, long> { [Ash] = 100 }.ToFrozenDictionary());

        var figures = ZoneFigures.Of([first, second], prices, run => run == first ? 500 : 0);

        Assert.Equal((1_000, 2_000, 400, 2_600), (figures.Received, figures.Worth, figures.Costs, figures.Net));
        Assert.Equal((25_000, 40, 20, 99, 1, 2), (figures.Experience, figures.Jobs, figures.Items[Ash], figures.Won, figures.Lost, figures.Sessions));

        // The second session counted no time: its ninety fights say nothing of their length.
        Assert.Equal(TimeSpan.FromMinutes(1), figures.Fight);
    }

    [Fact]
    public void TenMinutesOrASingleSessionAreFragileAndThreeThatAgreeAreReproduced()
    {
        Assert.Equal(ZoneTrust.Fragile, TrustOf((0.17, 1_000_000)));
        Assert.Equal(ZoneTrust.Fragile, TrustOf((8, 1_000_000)));
        Assert.Equal(ZoneTrust.Fragile, TrustOf((8, 1_000_000), (0.05, 10)));
        Assert.Equal(ZoneTrust.Fair, TrustOf((1, 100), (1, 120)));
        Assert.Equal(ZoneTrust.Reproduced, TrustOf((2, 200), (2, 240), (1.5, 120)));

        // As long, but one session made it all: luck.
        Assert.Equal(ZoneTrust.Fair, TrustOf((2, 2_000), (2, 40), (1.5, 20)));
    }

    [Fact]
    public void AFragilePlaceIsRankedBelowItsFigureAndNoOtherIs()
    {
        var fragile = new ZoneFigures(TimeSpan.FromMinutes(10), 1, 5, 0, 10_000_000, 0, 0, 0, 0, new Dictionary<int, double>(), ZoneTrust.Fragile);

        // Ten minutes at ten millions, where one million was expected: under two.
        Assert.InRange(fragile.Cautious(10_000_000, 1_000_000), 1_000_000, 2_000_000);
        Assert.InRange(fragile.Cautious(10_000_000, 0), 0, 1_000_000);
        Assert.Equal(10_000_000, (fragile with { Trust = ZoneTrust.Fair }).Cautious(10_000_000, 1_000_000));
    }

    [Fact]
    public void TheEstimatesAreCorrectedOnceThreePlacesTellAndNeverByTooMuch()
    {
        Assert.Null(ZoneFigures.Correction([(50, 100), (60, 100), (70, 0)]));
        Assert.Equal(0.6, ZoneFigures.Correction([(50, 100), (60, 100), (900, 100)])!.Value, 6);
        Assert.Equal(0.5, ZoneFigures.Correction([(1, 100), (2, 100), (3, 100)])!.Value, 6);
        Assert.Equal(1.5, ZoneFigures.Correction([(400, 100), (500, 100), (600, 100), (700, 100)])!.Value, 6);
    }
}
