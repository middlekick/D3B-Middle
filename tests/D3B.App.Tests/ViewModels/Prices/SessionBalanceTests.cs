using System.Collections.Frozen;
using D3B.App.ViewModels.Prices;
using D3B.Bot.Prices;
using D3B.Storage.Runs;

namespace D3B.App.Tests.ViewModels.Prices;

public sealed class SessionBalanceTests
{
    private static readonly DateTimeOffset _now = new(2026, 12, 29, 20, 0, 0, TimeSpan.Zero);

    private static RunRecord Run(int hoursAgo, double hours, long kamas, long items, string title = "Cloaque")
    {
        return new RunRecord { AccountId = 1, CharacterId = 2, Title = title, Activity = "Fights", StartedAt = _now.AddHours(-hoursAgo), LastAt = _now.AddHours(hours - hoursAgo), EndedAt = _now.AddHours(hours - hoursAgo), Kamas = kamas, Items = new() { [303] = items, [999] = 5 } };
    }

    [Fact]
    public void ASessionIsWorthItsLootAndKamasAndIsComparedWithTheLastOneOfItsName()
    {
        var prices = new PriceBook();
        var run = Run(1, 1, 500, 55);
        RunRecord[] runs = [Run(9, 1, 0, 900), Run(6, 2, 1_000, 90), Run(4, 0.01, 0, 50), Run(3, 1, 0, 1, "Ortie"), run];

        prices.Learn(new DateOnly(2026, 12, 29), new Dictionary<int, long> { [303] = 100 }.ToFrozenDictionary());

        var balance = SessionBalance.Of(run, runs, prices);

        // 6,000 kamas an hour against 5,000: neither the older one, nor the one too short to say, nor another's.
        Assert.Equal((6_000, 6_000.0), (balance.Kamas, balance.PerHour!.Value));
        Assert.Equal(0.2, balance.Change!.Value, 3);
        Assert.Equal((303, 5_500), Assert.Single(balance.Best));
        Assert.Null(SessionBalance.Of(runs[0], runs, prices).Change);
        Assert.Null(SessionBalance.Of(runs[2], runs, prices).PerHour);
    }
}
