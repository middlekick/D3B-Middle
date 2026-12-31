namespace D3B.App.ViewModels.Releases;

/// <summary>A list of the page « This version » (D763).</summary>
/// <param name="Name">Its name.</param>
/// <param name="Lines">What it lists.</param>
internal sealed record ReleaseGroupViewModel(string Name, IReadOnlyList<string> Lines);
