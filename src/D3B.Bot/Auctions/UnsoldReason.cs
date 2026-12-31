namespace D3B.Bot.Auctions;

/// <summary>Why the sale left an item in the bags (D642).</summary>
public enum UnsoldReason
{
    /// <summary>Nobody sells the item in a lot size the character could sell.</summary>
    NoPrice,

    /// <summary>The lowest prices are too far from the item's average price.</summary>
    AbnormalPrice,

    /// <summary>The lowest prices are too far from the item's average price, or nothing says what it is worth: the owner is asked (D757).</summary>
    Unusual,

    /// <summary>A lot of it is worth less than the profile's least (D651).</summary>
    TooCheap,

    /// <summary>The house takes no item of this type or level from the character.</summary>
    NotTaken,

    /// <summary>The equipment is rolled better than the profile sells (D693).</summary>
    WellRolled,

    /// <summary>The owner protects it, or keeps what is held of it (D750).</summary>
    Held,

    /// <summary>The server refused the lot, or never answered.</summary>
    Refused,
}
