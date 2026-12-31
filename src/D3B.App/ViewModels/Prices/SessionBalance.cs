using D3B.Bot.Prices;
using D3B.Storage.Runs;

namespace D3B.App.ViewModels.Prices;

/// <summary>What a session is worth: its loot at the prices of its end and the kamas it brought, its costs taken off, against the last one alike (D656, D737).</summary>
/// <param name="Kamas">The kamas.</param>
/// <param name="Duration">How long it lasted.</param>
/// <param name="Best">The items that brought the most, by item, with what they are worth.</param>
/// <param name="Now">The kamas, its loot at today's prices of its server.</param>
/// <param name="Unpriced">How many of its items no price is known of.</param>
/// <param name="Origin">Where the prices of its loot come from.</param>
/// <param name="IsLootUnknown">Whether its loot went unrecorded: it then says nothing by the hour (D740).</param>
/// <param name="Change">How the kamas an hour moved since the last session of the same name by the same character; none for the first.</param>
internal sealed record SessionBalance(long Kamas, TimeSpan Duration, IReadOnlyList<(int ItemId, long Worth)> Best, long Now, int Unpriced, WorthOrigin Origin, bool IsLootUnknown, double? Change)
{
    /// <summary>The shortest session whose kamas an hour say something.</summary>
    public static readonly TimeSpan Shortest = TimeSpan.FromMinutes(5);

    /// <summary>Gets the kamas an hour; none for a session too short to say.</summary>
    public double? PerHour => Said(Kamas);

    private double? PerHourNow => Said(Now);

    /// <summary>Reckons a session's.</summary>
    /// <param name="run">The session.</param>
    /// <param name="runs">Every session, among which the last one alike.</param>
    /// <param name="prices">The prices known now: two sessions are compared at the same ones, so that only what was farmed is.</param>
    /// <returns>The balance.</returns>
    public static SessionBalance Of(RunRecord run, IReadOnlyList<RunRecord> runs, PriceBook prices)
    {
        var balance = Alone(run, prices);
        var last = runs.Where(other => other.StartedAt < run.StartedAt && other.Title == run.Title && other.Activity == run.Activity && other.AccountId == run.AccountId && other.CharacterId == run.CharacterId)
            .OrderByDescending(other => other.StartedAt)
            .Select(other => Alone(other, prices).PerHourNow)
            .FirstOrDefault(perHour => perHour > 0);

        return last is { } before && balance.PerHourNow is { } now ? balance with { Change = (now / before) - 1 } : balance;
    }

    private static SessionBalance Alone(RunRecord run, PriceBook prices)
    {
        var worth = RunWorth.Of(run, prices);

        return new SessionBalance(
            run.Net + worth.Of(run.Items),
            run.StoppedAt - run.StartedAt,
            [.. run.Items.Select(pair => (pair.Key, Worth: pair.Value * worth.Prices.GetValueOrDefault(pair.Key))).Where(pair => pair.Worth > 0).OrderByDescending(pair => pair.Worth).Take(3)],
            run.Net + prices.For(run.ServerId).WorthOf(run.Items),
            worth.Unpriced(run.Items).Count(),
            worth.Origin,
            run.IsLootUnknown,
            null);
    }

    private double? Said(long kamas)
    {
        return Duration >= Shortest && !IsLootUnknown ? kamas / Duration.TotalHours : null;
    }
}
