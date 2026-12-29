using Avalonia.Media;

namespace D3B.App.ViewModels.Prices;

/// <summary>An item of the prices' tab (D655).</summary>
/// <param name="Icon">Its icon, or <see langword="null"/> when the pack holds none.</param>
/// <param name="Name">Its name.</param>
/// <param name="Where">Where it comes from: a profession, or the monster most likely to drop it.</param>
/// <param name="Price">Its average price.</param>
/// <param name="Change">How the price moved since the day before known, empty when nothing says.</param>
/// <param name="IsUp">Whether it rose.</param>
/// <param name="IsDown">Whether it fell.</param>
internal sealed record PriceItemViewModel(IImage? Icon, string Name, string Where, string Price, string Change, bool IsUp, bool IsDown);
