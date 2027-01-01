namespace D3B.App.ViewModels.Dofus;

/// <summary>How far a collection is (D813).</summary>
/// <param name="Name">What is collected.</param>
/// <param name="Standing">How many are had, of how many.</param>
/// <param name="Share">The same, in percent.</param>
/// <param name="Lines">What else is known: the doubles, what may be exchanged, the cost and the time left.</param>
/// <param name="IsFragile">Whether its time is reckoned rather than measured.</param>
internal sealed record CollectionViewModel(string Name, string Standing, double Share, IReadOnlyList<string> Lines, bool IsFragile = false);
