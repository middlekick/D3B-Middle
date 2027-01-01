using D3B.Bot.Crafting;

namespace D3B.Studio.Targets;

/// <summary>A result asked for, and how it is to be had.</summary>
/// <param name="Id">Its id.</param>
/// <param name="Kind">What it is counted in.</param>
/// <param name="ThingId">The item's or the profession's id; 0 for the others.</param>
/// <param name="Amount">How many, or which level.</param>
public sealed record Target(string Id, TargetKind Kind, int ThingId, int Amount)
{
    /// <summary>Gets what brings it.</summary>
    public TargetWay Way { get; init; }

    /// <summary>Gets the id of the profile played, for <see cref="TargetWay.Profile"/>.</summary>
    public string? Profile { get; init; }

    /// <summary>Gets what the ingredients are chosen for, for <see cref="TargetWay.Craft"/> (D826).</summary>
    public CraftPace Pace { get; init; }

    /// <summary>Gets the most kamas a start may spend at the auction house; 0 to buy nothing.</summary>
    public int Budget { get; init; }

    /// <summary>Gets whether it counts an item.</summary>
    public bool IsItem => Kind is TargetKind.Stock or TargetKind.Item;
}
