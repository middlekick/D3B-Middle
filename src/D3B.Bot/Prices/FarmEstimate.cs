namespace D3B.Bot.Prices;

/// <summary>What fighting in a sub-area should bring a character, reckoned rather than measured (D655).</summary>
/// <param name="SubAreaId">The sub-area.</param>
/// <param name="PerFight">The kamas a fight's loot is worth, at the average prices.</param>
/// <param name="Fight">How long a fight and what comes before the next should last.</param>
/// <param name="Share">How many times over the character outlasts the group; under 1, the group wins.</param>
/// <param name="Best">The items that bring the most, by item, with their part of a fight's worth.</param>
public sealed record FarmEstimate(int SubAreaId, double PerFight, TimeSpan Fight, double Share, IReadOnlyList<(int ItemId, double Worth)> Best)
{
    /// <summary>Gets whether the sub-area opens a few weeks a year only.</summary>
    public bool IsSeasonal { get; init; }

    /// <summary>Gets the kamas an hour.</summary>
    public double PerHour => PerFight / Fight.TotalHours;
}
