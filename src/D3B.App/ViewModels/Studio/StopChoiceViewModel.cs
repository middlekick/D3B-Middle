using System.Windows.Input;

namespace D3B.App.ViewModels.Studio;

/// <summary>A stop offered: who stops, in words (D796).</summary>
/// <param name="Scope">Who.</param>
/// <param name="Name">Its name.</param>
/// <param name="Detail">What it does.</param>
/// <param name="IsOn">Whether it is the one chosen.</param>
/// <param name="ChooseCommand">Chooses it.</param>
internal sealed record StopChoiceViewModel(StopScope Scope, string Name, string Detail, bool IsOn, ICommand ChooseCommand);
