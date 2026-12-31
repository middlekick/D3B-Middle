using Avalonia.Media;

namespace D3B.App.ViewModels.Prices;

/// <summary>An item of the prices' tab (D655, D685).</summary>
internal sealed record PriceItemViewModel
{
    private readonly Lazy<PriceHistoryViewModel>? _history;

    /// <summary>Gets its icon, or <see langword="null"/> when the pack holds none.</summary>
    public IImage? Icon { get; init; }

    /// <summary>Gets its name.</summary>
    public required string Name { get; init; }

    /// <summary>Gets its level and its type.</summary>
    public string Kind { get; init; } = "";

    /// <summary>Gets where it comes from: a profession, or the monster most likely to drop it.</summary>
    public string Where { get; init; } = "";

    /// <summary>Gets what its ingredients cost and what is left once sold, empty for an item nobody crafts.</summary>
    public string Craft { get; init; } = "";

    /// <summary>Gets whether it sells for more than its ingredients.</summary>
    public bool IsGain { get; init; }

    /// <summary>Gets its average price.</summary>
    public required string Price { get; init; }

    /// <summary>Gets how the price moved since the day before known, empty when nothing says.</summary>
    public string Change { get; init; } = "";

    /// <summary>Gets whether it rose.</summary>
    public bool IsUp { get; init; }

    /// <summary>Gets whether it fell.</summary>
    public bool IsDown { get; init; }

    /// <summary>Gets whether the price was read in the auction house, rather than the game's average (D694).</summary>
    public bool IsRead { get; init; }

    /// <summary>Gets where the price comes from.</summary>
    public string Origin { get; init; } = "";

    /// <summary>Gets when it was read and the price of each lot, or what an average is.</summary>
    public string OriginTip { get; init; } = "";

    /// <summary>Gets what it sold at over time, read once looked at (D755).</summary>
    public PriceHistoryViewModel? History => _history?.Value;

    /// <summary>Initializes a new instance of the <see cref="PriceItemViewModel"/> class.</summary>
    /// <param name="history">Makes its history.</param>
    public PriceItemViewModel(Lazy<PriceHistoryViewModel>? history = null)
    {
        _history = history;
    }
}
