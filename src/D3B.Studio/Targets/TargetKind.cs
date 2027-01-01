namespace D3B.Studio.Targets;

/// <summary>What a result asked for is counted in (D824).</summary>
public enum TargetKind
{
    /// <summary>So many of an item in the bank, and never fewer.</summary>
    Stock,

    /// <summary>So many of an item, in the bags or the bank.</summary>
    Item,

    /// <summary>So many kamas in the character's purse.</summary>
    Kamas,

    /// <summary>The character's level.</summary>
    Level,

    /// <summary>A gathering profession's level.</summary>
    Job,
}
