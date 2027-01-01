namespace D3B.App.Hosting;

/// <summary>What the map shows, as <c>app.json</c> keeps it for the next start (D806).</summary>
/// <param name="Hints">Whether the points of interest show.</param>
/// <param name="HiddenHints">Their categories left out.</param>
/// <param name="Resources">The resources ticked.</param>
/// <param name="Layers">The layers ticked, by name.</param>
/// <param name="Shade">What the zones' color tells, by name.</param>
/// <param name="Grid">Whether the grid shows.</param>
/// <param name="Shared">Whether the squares of several maps are marked.</param>
internal sealed record MapChoice(bool Hints = true, IReadOnlyList<int>? HiddenHints = null, IReadOnlyList<int>? Resources = null, IReadOnlyList<string>? Layers = null, string? Shade = null, bool Grid = true, bool Shared = true)
{
    /// <summary>Gets whether another choice shows the same.</summary>
    /// <param name="other">The other.</param>
    /// <returns>Whether it does.</returns>
    public bool IsSame(MapChoice other)
    {
        ArgumentNullException.ThrowIfNull(other);

        return Hints == other.Hints && Grid == other.Grid && Shared == other.Shared && (Shade ?? "") == (other.Shade ?? "")
            && (HiddenHints ?? []).SequenceEqual(other.HiddenHints ?? []) && (Resources ?? []).SequenceEqual(other.Resources ?? []) && (Layers ?? []).SequenceEqual(other.Layers ?? []);
    }
}
