using Avalonia.Media;

namespace D3B.App.ViewModels.Dofus;

/// <summary>Something several goals have in common (D813).</summary>
/// <param name="Icon">Its picture, for an item.</param>
/// <param name="Name">Its name.</param>
/// <param name="Kind">What it is, in words.</param>
/// <param name="Goals">The goals it serves.</param>
/// <param name="Count">How many goals it serves, in words.</param>
internal sealed record CrossingViewModel(IImage? Icon, string Name, string Kind, string Goals, string Count);
