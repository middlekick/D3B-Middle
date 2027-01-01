using CommunityToolkit.Mvvm.Input;

namespace D3B.App.ViewModels.Targets;

/// <summary>A way to have a result, as its sheet shows it (D825).</summary>
/// <param name="Rank">Whether it is the way advised, and what it is the best at.</param>
/// <param name="Name">What is done.</param>
/// <param name="Time">How long, as a range, and how far it is borne out.</param>
/// <param name="Cost">What it costs.</param>
/// <param name="Hand">What is left to the player.</param>
/// <param name="IsChosen">Whether the result is set to it.</param>
/// <param name="ChooseCommand">Sets the result to it.</param>
internal sealed record TargetOfferViewModel(string Rank, string Name, string Time, string Cost, string Hand, bool IsChosen, IRelayCommand ChooseCommand);
