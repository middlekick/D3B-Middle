namespace D3B.Bot.Auctions;

/// <summary>The sale's settings: what to sell, what never to, and at which prices (D642).</summary>
/// <remarks>An item is sold when its house, its type or the item itself is chosen, and neither its type nor itself is excluded.</remarks>
public sealed class SellSettings
{
    /// <summary>The type of the dungeons' keys, in the client's tables.</summary>
    public const int KeyType = 84;

    /// <summary>Gets or sets the houses whose every item is sold.</summary>
    public IReadOnlyList<AuctionHouseKind> Houses { get; set; } = [AuctionHouseKind.Resources, AuctionHouseKind.Consumables];

    /// <summary>Gets or sets the types of items sold, by their ids.</summary>
    public IReadOnlyList<int> Types { get; set; } = [];

    /// <summary>Gets or sets the items sold, by their ids.</summary>
    public IReadOnlyList<int> Items { get; set; } = [];

    /// <summary>Gets or sets the types of items never sold, whatever chose them: the dungeons' keys unless the profile says otherwise.</summary>
    public IReadOnlyList<int> ExcludedTypes { get; set; } = [KeyType];

    /// <summary>Gets or sets the items never sold, whatever chose them.</summary>
    public IReadOnlyList<int> ExcludedItems { get; set; } = [];

    /// <summary>Gets or sets whether what the bags hold is sold.</summary>
    public bool FromBags { get; set; } = true;

    /// <summary>Gets or sets whether what the bank holds is sold too: from the house itself (D698), or, should the house not show it, taken out by the pods the character has left, the dearest lots first (D651).</summary>
    public bool FromBank { get; set; }

    /// <summary>Gets or sets whether what the haven bag holds is sold too, from the house itself (D698).</summary>
    public bool FromHavenBag { get; set; }

    /// <summary>Gets or sets how many of each item are never sold, in the bags or back in the bank they came from.</summary>
    public int Keep { get; set; }

    /// <summary>Gets or sets the smallest lot put on sale, so that single objects do not fill the house.</summary>
    public AuctionLotSize SmallestLot { get; set; } = AuctionLotSize.One;

    /// <summary>Gets or sets the least a lot is worth to be put on sale, in kamas; 0 for any (D651).</summary>
    public int LeastLotValue { get; set; }

    /// <summary>Gets or sets the most lots of one item a sale puts, so that one item does not fill the house; 0 for no limit (D651).</summary>
    public int MostLots { get; set; }

    /// <summary>Gets or sets the least a lot is sold at, in percent of what its objects are worth at the game's average price.</summary>
    public int LeastPrice { get; set; } = 50;

    /// <summary>Gets or sets how well an equipment may be rolled to be sold, in percent of its best roll: the lowest price is that of the worst roll (D693).</summary>
    public int MostQuality { get; set; } = 95;

    /// <summary>Gets or sets whether the sale only reads the prices and says what it would sell.</summary>
    public bool DryRun { get; set; }

    /// <summary>Gets or sets whether the journeys to the houses may teleport to a zaap.</summary>
    public bool UseZaaps { get; set; } = true;
}
