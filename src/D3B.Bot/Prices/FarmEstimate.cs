namespace D3B.Bot.Prices;

/// <summary>What fighting in a sub-area, or going through a dungeon, should bring a character, reckoned rather than measured (D655).</summary>
/// <param name="SubAreaId">The sub-area.</param>
/// <param name="PerFight">The kamas a fight's loot is worth, at the average prices; a whole run's, its keys paid, for a dungeon.</param>
/// <param name="Fight">How long a fight, or a dungeon's run, and what comes before the next should last.</param>
/// <param name="Share">How many times over the character outlasts the group; under 1, the group wins.</param>
/// <param name="Best">The items that bring the most, by item, with their part of a fight's worth.</param>
public sealed record FarmEstimate(int SubAreaId, double PerFight, TimeSpan Fight, double Share, IReadOnlyList<(int ItemId, double Worth)> Best)
{
    /// <summary>Gets the dungeon gone through, or <see langword="null"/> for the open world.</summary>
    public int? DungeonId { get; init; }

    /// <summary>Gets whether the sub-area opens a few weeks a year only.</summary>
    public bool IsSeasonal { get; init; }

    /// <summary>Gets how many of each item a fight, or a run of a dungeon, gives on average (D782).</summary>
    public IReadOnlyDictionary<int, double> Items { get; init; } = new Dictionary<int, double>();

    /// <summary>Gets the kamas an hour.</summary>
    public double PerHour => PerFight / Fight.TotalHours;
}
