namespace D3B.Bot.Auctions;

/// <summary>Why an item was not bought, or not all of it (D702).</summary>
public enum UnboughtReason
{
    /// <summary>Nobody sells it.</summary>
    NoOffer,

    /// <summary>Its lowest price is over the profile's limit.</summary>
    TooDear,

    /// <summary>The profile lets it be bought, but far over what it is worth: the owner is asked (D757).</summary>
    Unusual,

    /// <summary>The game has no average price of it, and the profile gives it no price.</summary>
    NoLimit,

    /// <summary>What is left of the profile's budget buys none.</summary>
    Budget,

    /// <summary>What is left of the owner's limits buys none, or the spending is cut (D751).</summary>
    Limits,

    /// <summary>The character has not the kamas.</summary>
    Kamas,

    /// <summary>The bags have no room for it.</summary>
    NoRoom,

    /// <summary>No auction house takes it.</summary>
    NotTaken,

    /// <summary>Its auction house cannot be reached or opened.</summary>
    NoHouse,

    /// <summary>The server refused the purchase, or never answered.</summary>
    Refused,
}
