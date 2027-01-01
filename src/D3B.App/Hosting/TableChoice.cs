namespace D3B.App.Hosting;

/// <summary>A table as the owner left it (D819).</summary>
/// <param name="Widths">The widths changed, by column.</param>
/// <param name="Hidden">The columns hidden.</param>
/// <param name="Sort">The column it is sorted by, or <see langword="null"/> for the table's own order.</param>
/// <param name="IsDescending">Whether from the greatest.</param>
internal sealed record TableChoice(IReadOnlyDictionary<string, double> Widths, IReadOnlyList<string> Hidden, string? Sort = null, bool IsDescending = false);
