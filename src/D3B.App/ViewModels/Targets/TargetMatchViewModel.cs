using Avalonia.Media;
using CommunityToolkit.Mvvm.Input;

namespace D3B.App.ViewModels.Targets;

/// <summary>An item whose name holds what is typed (D824).</summary>
/// <param name="Name">Its name.</param>
/// <param name="Icon">Its picture, when the client's is there.</param>
/// <param name="ChooseCommand">Chooses it.</param>
internal sealed record TargetMatchViewModel(string Name, IImage? Icon, IRelayCommand ChooseCommand);
