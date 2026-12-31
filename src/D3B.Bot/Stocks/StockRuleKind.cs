namespace D3B.Bot.Stocks;

/// <summary>What a rule of the owner's keeps from leaving (D750).</summary>
public enum StockRuleKind
{
    /// <summary>All of it: nothing sells, gives, crafts or hands it over.</summary>
    Protect = 1,

    /// <summary>A quantity, for one use.</summary>
    Reserve = 2,

    /// <summary>A quantity, whatever the use: only what is above it goes.</summary>
    Keep = 3,
}
