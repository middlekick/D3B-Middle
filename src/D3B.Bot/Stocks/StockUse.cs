namespace D3B.Bot.Stocks;

/// <summary>A way for an object to leave its owner (D750).</summary>
public enum StockUse
{
    /// <summary>None of the bots' own: an aim of the owner's.</summary>
    Other = 0,

    /// <summary>Put on sale.</summary>
    Sale = 1,

    /// <summary>Given to the guild's chest.</summary>
    GuildChest = 2,

    /// <summary>Used up by a craft.</summary>
    Craft = 3,

    /// <summary>Handed over for a quest or an offering.</summary>
    Quest = 4,
}
