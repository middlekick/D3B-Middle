namespace D3B.App.ViewModels.Home;

/// <summary>A line of the check before an activity starts (D674).</summary>
/// <param name="Text">What it says.</param>
/// <param name="IsProblem">Whether it will hold the activity up.</param>
internal sealed record DepartureNoteViewModel(string Text, bool IsProblem);
