using System.Windows.Input;

namespace D3B.App.ViewModels.Home;

/// <summary>A line of the day's list (D828).</summary>
/// <param name="Kind">What it is about.</param>
/// <param name="Text">What there is to do.</param>
/// <param name="Open">Opens the page where it is done.</param>
/// <param name="Done">Hides it until tomorrow.</param>
internal sealed record DailyLineViewModel(DailyKind Kind, string Text, ICommand Open, ICommand Done);
