using D3B.App.ViewModels.Prices;
using D3B.Bot.Prices;
using D3B.Storage.Runs;

namespace D3B.App.ViewModels.Teams;

/// <summary>What a composition brought over its sessions (D802).</summary>
/// <remarks>The sessions are linked by what the recorder keeps of each, its leader: those of before the teams count too.</remarks>
/// <param name="Members">Its members' names, the leader first.</param>
/// <param name="Sessions">How many sessions of its leader.</param>
/// <param name="Time">The time they lasted, the leader's.</param>
/// <param name="Won">The fights won, each counted once.</param>
/// <param name="Lost">The fights lost.</param>
/// <param name="Received">The kamas every member received, less what each spent.</param>
/// <param name="Loot">What their loot is worth.</param>
/// <param name="Experience">The experience they all gained.</param>
internal sealed record TeamRunFigures(IReadOnlyList<string> Members, int Sessions, TimeSpan Time, int Won, int Lost, long Received, long Loot, long Experience)
{
    /// <summary>Gets the time under which a composition's rates say little.</summary>
    public static TimeSpan Enough => TimeSpan.FromHours(1);

    /// <summary>Gets whether it played long enough to be compared.</summary>
    public bool IsMeasured => Time >= Enough;

    /// <summary>Gives a figure an hour.</summary>
    /// <param name="figure">The figure.</param>
    /// <returns>The figure, by hour of the leader's time.</returns>
    public double PerHour(long figure)
    {
        return Time > TimeSpan.Zero ? figure / Time.TotalHours : 0;
    }

    /// <summary>Gathers the teams' sessions by who was in them, the best known first.</summary>
    /// <param name="runs">The sessions.</param>
    /// <param name="prices">The prices, for the sessions that kept none.</param>
    /// <returns>A row by composition: those played long enough first, by what an hour brings.</returns>
    public static IReadOnlyList<TeamRunFigures> Of(IReadOnlyList<RunRecord> runs, PriceBook? prices)
    {
        ArgumentNullException.ThrowIfNull(runs);

        var followed = runs.Where(run => run.LeaderId is { } leader && leader != run.CharacterId).ToLookup(run => (run.LeaderId!.Value, run.ServerId));
        var sessions = new List<(string Key, TeamRunFigures Figures)>();

        foreach (var led in runs.Where(run => run.LeaderId == run.CharacterId))
        {
            var time = led.StoppedAt - led.StartedAt;

            // A member there less than half of the time does not make the composition, but what it brought is not lost.
            var slices = followed[(led.CharacterId, led.ServerId)].Select(run => RunSlice.Of(run, led.StartedAt, led.StoppedAt)).OfType<RunSlice>().ToList();
            var members = slices.GroupBy(slice => slice.Run.CharacterId).Where(own => RunSlice.AddedTime(own) * 2 >= time).OrderBy(own => own.Key).Select(own => (own.Key, own.First().Run.CharacterName)).ToList();

            if (time <= TimeSpan.Zero || members.Count is 0)
                continue;

            sessions.Add((
                $"{led.ServerId}|{led.CharacterId}|{string.Join(',', members.Select(member => member.Key))}",
                new TeamRunFigures(
                    [led.CharacterName, .. members.Select(member => member.CharacterName)],
                    1,
                    time,
                    led.FightsWon,
                    led.FightsLost,
                    led.Net + slices.Sum(slice => slice.Brought.Kamas + slice.Brought.Aside),
                    RunWorth.Of(led, prices).Of(led.Items) + slices.Sum(slice => RunWorth.Of(slice.Run, prices).Of(slice.Brought.Items)),
                    led.Experience + slices.Sum(slice => slice.Brought.Experience))));
        }

        return
        [
            .. sessions.GroupBy(session => session.Key, session => session.Figures)
                .Select(own => own.Aggregate((one, other) => one with { Sessions = one.Sessions + 1, Time = one.Time + other.Time, Won = one.Won + other.Won, Lost = one.Lost + other.Lost, Received = one.Received + other.Received, Loot = one.Loot + other.Loot, Experience = one.Experience + other.Experience }))
                .OrderByDescending(row => row.IsMeasured).ThenByDescending(row => row.PerHour(row.Received + row.Loot)),
        ];
    }
}
