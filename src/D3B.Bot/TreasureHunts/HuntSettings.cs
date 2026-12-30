using D3B.Bot.Fights;

namespace D3B.Bot.TreasureHunts;

/// <summary>The treasure hunts' settings (D661).</summary>
public sealed class HuntSettings
{
    /// <summary>Gets or sets how many hunts the activity finishes; 0 goes on until none can be taken.</summary>
    public int Hunts { get; set; } = 1;

    /// <summary>Gets or sets whether the chest a hunt gives is opened, which finishes the daily quest.</summary>
    public bool OpenChests { get; set; } = true;

    /// <summary>Gets or sets the share of its life, in percent, the character heals to before the chest's fight.</summary>
    public int LifeShare { get; set; } = 80;

    /// <summary>Gets or sets the food the character eats, by item, in this order; the bags' when none is chosen.</summary>
    public IReadOnlyList<int> Food { get; set; } = [];

    /// <summary>Gets or sets where the character and its companion stand as a fight starts; as the host's settings say unless the profile says otherwise (D699).</summary>
    public PlacementChoice Placement { get; set; }

    /// <summary>Gets or sets whether the AI strikes the enemies' summons only when nothing else is in reach (D634).</summary>
    public bool IgnoreSummons { get; set; }

    /// <summary>Gets or sets whether the journeys may teleport to a zaap.</summary>
    public bool UseZaaps { get; set; } = true;
}
