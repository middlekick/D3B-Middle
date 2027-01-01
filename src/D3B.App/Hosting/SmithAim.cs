namespace D3B.App.Hosting;

/// <summary>What the owner wants of an item's lines, kept for every item of its kind (D814).</summary>
/// <param name="Goals">The value each effect goes to; one without is left as it is.</param>
/// <param name="First">The effects whose runes come first.</param>
internal sealed record SmithAim(IReadOnlyDictionary<int, int> Goals, IReadOnlyList<int> First);
