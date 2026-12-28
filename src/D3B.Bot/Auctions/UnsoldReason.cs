namespace D3B.Bot.Auctions;

/// <summary>Why the sale left an item in the bags (D642).</summary>
public enum UnsoldReason
{
    /// <summary>Nobody sells the item in a lot size the character could sell.</summary>
    NoPrice,

    /// <summary>The lowest prices are too far from the item's average price.</summary>
    AbnormalPrice,

    /// <summary>The house takes no item of this type or level from the character.</summary>
    NotTaken,

    /// <summary>The server refused the lot, or never answered.</summary>
    Refused,

    /// <summary>The character has as many lots on sale as the house lets it.</summary>
    HouseFull,
}
