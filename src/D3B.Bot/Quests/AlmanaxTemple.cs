using System.Collections.Frozen;

namespace D3B.Bot.Quests;

/// <summary>The Almanax's temple: who takes the offering, and the halls whose altar the season asks to pray at (D646).</summary>
/// <remarks>
/// The client's table gives most objectives of an offering the temple's coordinates alone, where 21 maps stand. Its atlas names four
/// halls to a season, each with its altar; the seasons turn on the days the client's calendar gives.
/// </remarks>
public static class AlmanaxTemple
{
    /// <summary>The NPC the offering is given to, who starts the day's quest.</summary>
    public const int KeeperNpcId = 1_625;

    /// <summary>The map the keeper stands on.</summary>
    public const long KeeperMapId = 101_450_251;

    private static readonly FrozenSet<long> _spring = FrozenSet.Create(101_452_289L, 101_452_291L, 101_452_293L, 101_452_295L);
    private static readonly FrozenSet<long> _summer = FrozenSet.Create(101_453_313L, 101_453_315L, 101_453_317L, 101_453_319L);
    private static readonly FrozenSet<long> _autumn = FrozenSet.Create(101_450_241L, 101_450_243L, 101_450_245L, 101_450_247L);
    private static readonly FrozenSet<long> _winter = FrozenSet.Create(101_451_265L, 101_451_267L, 101_451_269L, 101_451_271L);

    /// <summary>Gets the halls of a day's season.</summary>
    /// <param name="day">The day.</param>
    /// <returns>The halls' maps.</returns>
    public static IReadOnlySet<long> HallsOf(DateTimeOffset day)
    {
        return ((day.Month * 100) + day.Day) switch
        {
            < 320 or >= 1_221 => _winter,
            < 621 => _spring,
            < 922 => _summer,
            _ => _autumn,
        };
    }
}
