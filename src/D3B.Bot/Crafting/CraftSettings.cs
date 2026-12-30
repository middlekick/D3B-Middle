using D3B.Bot.Auctions;
using D3B.Bot.Settings;

namespace D3B.Bot.Crafting;

/// <summary>The crafting activity's settings (D704).</summary>
public sealed class CraftSettings : PurchaseSettings
{
    /// <summary>Gets or sets the items to craft, and how many of each.</summary>
    public IReadOnlyList<ItemAmount> Items { get; set; } = [];

    /// <summary>Gets or sets what the ingredients are chosen for.</summary>
    public CraftPace Pace { get; set; } = CraftPace.Cheapest;

    /// <summary>Gets or sets whether the ingredients are taken out of the bank.</summary>
    public bool UseBank { get; set; } = true;

    /// <summary>Gets or sets whether what was crafted goes to the bank as the character comes back for more ingredients.</summary>
    public bool BankProducts { get; set; } = true;

    /// <summary>Gets or sets whether an ingredient the character's professions can craft is.</summary>
    public bool CraftIngredients { get; set; } = true;

    /// <summary>Gets or sets whether the ingredients the character's professions gather are harvested.</summary>
    public bool Harvest { get; set; } = true;

    /// <summary>Gets or sets whether the monsters that drop an ingredient are fought.</summary>
    public bool Fight { get; set; }

    /// <summary>Gets or sets how many minutes an ingredient is harvested or fought for without one more of it before another way is tried.</summary>
    public int GatherMinutes { get; set; } = 30;

    /// <summary>Gets or sets whether the journeys may take a zaap.</summary>
    public bool UseZaaps { get; set; } = true;
}
