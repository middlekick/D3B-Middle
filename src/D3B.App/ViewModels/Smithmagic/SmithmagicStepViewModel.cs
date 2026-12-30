using Avalonia.Media;

namespace D3B.App.ViewModels.Smithmagic;

/// <summary>A rune to put on the item, and how many (D671).</summary>
/// <param name="Icon">The rune's icon, or <see langword="null"/> when the pack holds none.</param>
/// <param name="Name">How many, and its name.</param>
/// <param name="Detail">What it adds and what it weighs.</param>
/// <param name="Price">What they cost at the average price, empty when unknown.</param>
internal sealed record SmithmagicStepViewModel(IImage? Icon, string Name, string Detail, string Price)
{
    /// <summary>Gets its place in the order to put the runes, empty when there is none.</summary>
    public string Order { get; init; } = "";
}
