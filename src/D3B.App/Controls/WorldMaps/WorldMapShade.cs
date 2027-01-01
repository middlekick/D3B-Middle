using Avalonia.Media;

namespace D3B.App.Controls.WorldMaps;

/// <summary>A zone colored under everything the map draws (D807).</summary>
/// <param name="Spans">Its squares, those side by side as one: the first's place and how many.</param>
/// <param name="Color">Its color, which lets the map be seen through.</param>
internal sealed record WorldMapShade(IReadOnlyList<(int X, int Y, int Length)> Spans, Color Color)
{
    /// <summary>Joins the squares side by side: a zone of thirty maps is some six rectangles to draw.</summary>
    /// <param name="squares">The squares.</param>
    /// <returns>The spans.</returns>
    public static IReadOnlyList<(int X, int Y, int Length)> SpansOf(IEnumerable<(int X, int Y)> squares)
    {
        var spans = new List<(int X, int Y, int Length)>();

        foreach (var (x, y) in squares.Distinct().OrderBy(square => square.Y).ThenBy(square => square.X))
        {
            if (spans.Count > 0 && spans[^1] is var last && last.Y == y && last.X + last.Length == x)
                spans[^1] = last with { Length = last.Length + 1 };
            else
                spans.Add((x, y, 1));
        }

        return spans;
    }
}
