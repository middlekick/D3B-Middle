namespace D3B.App.ViewModels.World;

/// <summary>What the zones' color tells (D807).</summary>
internal enum WorldShadeKind
{
    /// <summary>No color.</summary>
    None,

    /// <summary>The kamas an hour, costs taken off.</summary>
    Kamas,

    /// <summary>The experience an hour.</summary>
    Experience,

    /// <summary>The items an hour.</summary>
    Items,

    /// <summary>The share of the time spent walking: the less, the better.</summary>
    Travel,

    /// <summary>The share of the fights lost: the less, the better.</summary>
    Losses,
}
