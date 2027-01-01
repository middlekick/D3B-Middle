namespace D3B.App.ViewModels.Statistics;

/// <summary>A fight told in detail, as its card says it (D804).</summary>
/// <param name="Title">Where and who.</param>
/// <param name="When">When it ended, and how it went.</param>
/// <param name="Facts">What the server told, one line each.</param>
/// <param name="Guesses">What may explain it, apart from the facts.</param>
/// <param name="IsLost">Whether it was lost.</param>
internal sealed record FightReportViewModel(string Title, string When, IReadOnlyList<string> Facts, IReadOnlyList<string> Guesses, bool IsLost)
{
    /// <summary>Gets a value indicating whether something may explain it.</summary>
    public bool HasGuesses => Guesses.Count > 0;
}
