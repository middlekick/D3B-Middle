namespace D3B.Bot.Crafting;

/// <summary>What the ingredients of a craft are chosen for (D704).</summary>
public enum CraftPace
{
    /// <summary>The fewest kamas: what is harvested, crafted or won in fights before what is bought.</summary>
    Cheapest,

    /// <summary>The least time: what may be bought is.</summary>
    Fastest,

    /// <summary>Between the two: what costs little beside the whole is bought, what costs much is got (D788).</summary>
    Balanced,
}
