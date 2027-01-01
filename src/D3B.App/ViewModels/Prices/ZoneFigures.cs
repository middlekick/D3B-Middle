using D3B.Bot.Prices;
using D3B.Storage.Runs;

namespace D3B.App.ViewModels.Prices;

/// <summary>What the sessions played at a place brought an hour, and how far it can be believed (D779, D780).</summary>
/// <param name="Played">The sessions' time, added.</param>
/// <param name="Sessions">How many there were.</param>
/// <param name="Won">The fights won.</param>
/// <param name="Lost">The fights lost.</param>
/// <param name="Received">The kamas received an hour: the fights, the quests, the rewards.</param>
/// <param name="Worth">What the loot is worth an hour, at the prices of now.</param>
/// <param name="Costs">The taxes, the travels, the keys and the stones an hour.</param>
/// <param name="Experience">The character's experience an hour.</param>
/// <param name="Jobs">The jobs' experience an hour.</param>
/// <param name="Items">The items an hour.</param>
/// <param name="Trust">How far it can be believed.</param>
internal sealed record ZoneFigures(TimeSpan Played, int Sessions, int Won, int Lost, double Received, double Worth, double Costs, double Experience, double Jobs, IReadOnlyDictionary<int, double> Items, ZoneTrust Trust)
{
    /// <summary>The places played enough a correction of the estimates asks for.</summary>
    public const int LeastPlaces = 3;

    // Under it, a session's rate says little of the place.
    private static readonly TimeSpan _shortest = TimeSpan.FromMinutes(10);

    // As long as a session must be to tell that another was not luck.
    private static readonly TimeSpan _telling = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan _fair = TimeSpan.FromHours(2);
    private static readonly TimeSpan _reproduced = TimeSpan.FromHours(5);

    /// <summary>Gets what came in an hour, nothing deducted: what an estimate reckons.</summary>
    public double Gross => Received + Worth;

    /// <summary>Gets what is left an hour once the costs are paid.</summary>
    public double Net => Gross - Costs;

    /// <summary>Gets how long a fight lasts, over the sessions that counted their time.</summary>
    public TimeSpan? Fight { get; private init; }

    /// <summary>Gets a value indicating whether the sessions gave anything at all: a walk through a town gives nothing.</summary>
    public bool IsFarmed => Gross > 0 || Experience > 0 || Jobs > 0;

    /// <summary>Counts what the sessions of a place brought.</summary>
    /// <param name="runs">The sessions.</param>
    /// <param name="prices">What the items are worth.</param>
    /// <param name="spentOn">The worth of what a session used up, such as its keys.</param>
    /// <returns>The figures.</returns>
    public static ZoneFigures Of(IReadOnlyList<RunRecord> runs, PriceBook prices, Func<RunRecord, long> spentOn)
    {
        var played = TimeSpan.FromTicks(runs.Sum(run => (run.StoppedAt - run.StartedAt).Ticks));
        var hours = Math.Max(played.TotalHours, 1.0 / 60);
        var costs = runs.ToDictionary(run => run, run => run.Costs + spentOn(run));
        var worths = runs.ToDictionary(run => run, run => prices.For(run.ServerId).WorthOf(run.Items));
        var timed = runs.Where(run => run.Times.Count > 0 && run.FightsWon + run.FightsLost > 0).ToList();

        return new ZoneFigures(
            played,
            runs.Count,
            runs.Sum(run => run.FightsWon),
            runs.Sum(run => run.FightsLost),
            runs.Sum(run => run.Kamas + run.Received) / hours,
            worths.Values.Sum() / hours,
            costs.Values.Sum() / hours,
            runs.Sum(run => run.Experience) / hours,
            runs.Sum(run => run.Jobs.Sum(job => job.Experience)) / hours,
            runs.SelectMany(run => run.Items).GroupBy(pair => pair.Key).ToDictionary(item => item.Key, item => item.Sum(pair => pair.Value) / hours),
            TrustOf(played, [.. runs.Select(run => (run.StoppedAt - run.StartedAt, (double)(run.Kamas + run.Received + worths[run] - costs[run])))]))
        {
            Fight = timed.Count is 0 ? null : TimeSpan.FromSeconds(timed.Sum(run => run.Times.GetValueOrDefault((int)RunPhase.Fight)) / (double)timed.Sum(run => run.FightsWon + run.FightsLost)),
        };
    }

    /// <summary>Tells how far what a place brought can be believed (D780).</summary>
    /// <param name="played">The sessions' time, added.</param>
    /// <param name="sessions">Each session's time, and what it brought.</param>
    /// <returns>The trust.</returns>
    public static ZoneTrust TrustOf(TimeSpan played, IReadOnlyList<(TimeSpan Played, double Net)> sessions)
    {
        if (played < _fair || sessions.Count(session => session.Played >= _shortest) < 2)
            return ZoneTrust.Fragile;

        var mean = sessions.Sum(session => session.Net) / played.TotalHours;
        var telling = sessions.Where(session => session.Played >= _telling).ToList();
        var alike = telling.Count(session => Math.Abs((session.Net / session.Played.TotalHours) - mean) <= mean / 2);

        return played >= _reproduced && alike >= 3 && alike * 3 >= telling.Count * 2 ? ZoneTrust.Reproduced : ZoneTrust.Fair;
    }

    /// <summary>Gets what the estimates are multiplied by, for what the places played really brought (D781).</summary>
    /// <param name="places">What each place played enough brought an hour, and what was expected of it.</param>
    /// <returns>The median gap, held between a half and one and a half; null when too few places tell.</returns>
    public static double? Correction(IEnumerable<(double Observed, double Expected)> places)
    {
        var gaps = places.Where(place => place.Expected > 0).Select(place => place.Observed / place.Expected).Order().ToList();

        return gaps.Count < LeastPlaces ? null : Math.Clamp((gaps[(gaps.Count - 1) / 2] + gaps[gaps.Count / 2]) / 2, 0.5, 1.5);
    }

    /// <summary>Gets what a place is ranked by: what it brought once believed, else as much of it as its hours are worth (D780).</summary>
    /// <param name="observed">What it brought an hour.</param>
    /// <param name="expected">What was expected of it, or none.</param>
    /// <returns>The rate to rank it by.</returns>
    public double Cautious(double observed, double expected)
    {
        return Trust is not ZoneTrust.Fragile ? observed : ((observed * Played.TotalHours) + (expected * _fair.TotalHours)) / (Played + _fair).TotalHours;
    }
}
