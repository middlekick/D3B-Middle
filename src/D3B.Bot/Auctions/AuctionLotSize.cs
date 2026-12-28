namespace D3B.Bot.Auctions;

/// <summary>The sizes of the lots an auction house sells, each its number of objects (D642).</summary>
public enum AuctionLotSize
{
    /// <summary>One object.</summary>
    One = 1,

    /// <summary>Ten objects.</summary>
    Ten = 10,

    /// <summary>A hundred objects.</summary>
    Hundred = 100,

    /// <summary>A thousand objects.</summary>
    Thousand = 1_000,
}
