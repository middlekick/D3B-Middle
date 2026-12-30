namespace D3B.Bot.Auctions;

/// <summary>How the purchase of a lot ended (D702).</summary>
public enum AuctionPurchaseOutcome
{
    /// <summary>The lot is in the bags.</summary>
    Bought,

    /// <summary>The server refused, such as for a price that changed since.</summary>
    Refused,

    /// <summary>The server never answered: the lot may be bought or not.</summary>
    NoAnswer,

    /// <summary>The house is not open to buy: nothing was asked.</summary>
    Closed,
}
