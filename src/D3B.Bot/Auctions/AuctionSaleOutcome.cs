namespace D3B.Bot.Auctions;

/// <summary>How putting a lot on sale ended (D642).</summary>
public enum AuctionSaleOutcome
{
    /// <summary>The lot is on sale.</summary>
    OnSale,

    /// <summary>The character has as many lots on sale as the house lets it.</summary>
    HouseFull,

    /// <summary>The server refused the lot, or never answered.</summary>
    Refused,

    /// <summary>The house is no longer open to sell, or the character lacks the stack.</summary>
    Closed,
}
