namespace D3B.Bot.Prices;

/// <summary>What to do with a lot on sale (D756).</summary>
public enum LotAdvice
{
    /// <summary>Its item was not read in the auction house lately: nothing can be said.</summary>
    Unread,

    /// <summary>Nobody sells one cheaper, or hardly.</summary>
    Cheapest,

    /// <summary>One sells cheaper, but the lot was put on sale less than a day ago.</summary>
    Wait,

    /// <summary>One sells far cheaper: its price should follow.</summary>
    Lower,

    /// <summary>One sells at a price too low to be followed.</summary>
    Abnormal,
}
