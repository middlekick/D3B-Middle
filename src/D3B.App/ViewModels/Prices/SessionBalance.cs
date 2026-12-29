using D3B.Bot.Prices;
using D3B.Storage.Runs;

namespace D3B.App.ViewModels.Prices;

/// <summary>What a session is worth: its loot at the average prices and the kamas won, against the last one alike (D656).</summary>
/// <param name="Kamas">The kamas.</param>
/// <param name="Duration">How long it lasted.</param>
/// <param name="Best">The items that brought the most, by item, with what they are worth.</param>
/// <param name="Change">How the kamas an hour moved since the last session of the same name by the same character; none for the first.</param>
internal sealed record SessionBalance(long Kamas, TimeSpan Duration, IReadOnlyList<(int ItemId, long Worth)> Best, double? Change)
{
    /// <summary>The shortest session whose kamas an hour say something.</summary>
    public static readonly TimeSpan Shortest = TimeSpan.FromMinutes(5);

    /// <summary>Gets the kamas an hour; none for a session too short to say.</summary>
    public double? PerHour => Duration >= Shortest ? Kamas / Duration.TotalHours : null;

    /// <summary>Reckons a session's.</summary>
    /// <param name="run">The session.</param>
    /// <param name="runs">Every session, among which the last one alike.</param>
    /// <param name="prices">The average prices, today's for the last session as well, so that only what was farmed is compared.</param>
    /// <returns>The balance.</returns>
    public static SessionBalance Of(RunRecord run, IReadOnlyList<RunRecord> runs, PriceBook prices)
    {
        var balance = Alone(run, prices);
        var last = runs.Where(other => other.StartedAt < run.StartedAt && other.Title == run.Title && other.Activity == run.Activity && other.AccountId == run.AccountId && other.CharacterId == run.CharacterId)
            .OrderByDescending(other => other.StartedAt)
            .Select(other => Alone(other, prices).PerHour)
            .FirstOrDefault(perHour => perHour > 0);

        return last is { } before && balance.PerHour is { } now ? balance with { Change = (now / before) - 1 } : balance;
    }

    private static SessionBalance Alone(RunRecord run, PriceBook prices)
    {
        var known = prices.Prices;
        var duration = (run.EndedAt ?? run.LastAt) - run.StartedAt;

        return new SessionBalance(
            run.Kamas + prices.WorthOf(run.Items),
            duration > TimeSpan.Zero ? duration : TimeSpan.Zero,
            [.. run.Items.Select(pair => (pair.Key, Worth: pair.Value * known.GetValueOrDefault(pair.Key))).Where(pair => pair.Worth > 0).OrderByDescending(pair => pair.Worth).Take(3)],
            null);
    }
}
