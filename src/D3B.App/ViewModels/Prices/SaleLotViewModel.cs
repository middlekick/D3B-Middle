namespace D3B.App.ViewModels.Prices;

/// <summary>Lots on sale alike, and what to do with them (D756).</summary>
/// <param name="Name">The lot, and how many of them.</param>
/// <param name="Detail">When they were put on sale and how long is left.</param>
/// <param name="Advice">What to do.</param>
/// <param name="Amount">The price of one of them.</param>
/// <param name="IsLower">Whether their price should be lowered.</param>
internal sealed record SaleLotViewModel(string Name, string Detail, string Advice, string Amount, bool IsLower)
{
    /// <summary>Gets since how long it waits, empty until that is long (D785).</summary>
    public string Waits { get; init; } = "";
}
