using CommunityToolkit.Mvvm.Input;

namespace D3B.App.ViewModels.Prices;

/// <summary>Someone whose prices were taken from a file (D720).</summary>
/// <param name="Name">Who, in the player's words.</param>
/// <param name="Detail">How much it gave, and how old.</param>
/// <param name="RemoveCommand">Forgets what it gave.</param>
internal sealed record ShareSourceViewModel(string Name, string Detail, IRelayCommand RemoveCommand);
