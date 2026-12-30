using Avalonia.Media;

namespace D3B.App.ViewModels.Prices;

/// <summary>One of the items that bring the most where a character farms (D685).</summary>
/// <param name="Icon">Its icon, or <see langword="null"/> when the pack holds none.</param>
/// <param name="Name">Its name.</param>
internal sealed record FarmLootViewModel(IImage? Icon, string Name);
