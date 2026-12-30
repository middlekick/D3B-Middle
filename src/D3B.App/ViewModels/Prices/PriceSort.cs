namespace D3B.App.ViewModels.Prices;

/// <summary>What the prices' tab puts first (D685).</summary>
internal enum PriceSort
{
    /// <summary>The dearest item.</summary>
    Price,

    /// <summary>The one whose price rose the most since the day before.</summary>
    Rise,

    /// <summary>The one worth the most over what its ingredients cost.</summary>
    Gain,
}
