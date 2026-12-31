namespace D3B.Bot.Stocks;

/// <summary>Where a character's objects are (D747). Kept by number: a place is never renumbered.</summary>
public enum StockPlace
{
    /// <summary>The bags of one character.</summary>
    Bags = 1,

    /// <summary>What one character wears.</summary>
    Worn = 2,

    /// <summary>The bank, which an account's characters of a server share.</summary>
    Bank = 3,

    /// <summary>The haven bag's chest, which they share too: measured on the captures of six of them.</summary>
    HavenBag = 4,

    /// <summary>The guild's chest, as the tab it was opened on showed it: the guild's, not theirs.</summary>
    GuildChest = 5,
}
