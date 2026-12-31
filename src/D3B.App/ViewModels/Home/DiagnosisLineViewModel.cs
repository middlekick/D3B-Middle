namespace D3B.App.ViewModels.Home;

/// <summary>A line of the diagnosis (D761).</summary>
/// <param name="Name">What was looked at.</param>
/// <param name="Text">What was found.</param>
/// <param name="IsProblem">Whether something is to be done.</param>
internal sealed record DiagnosisLineViewModel(string Name, string Text, bool IsProblem);
