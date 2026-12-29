namespace D3B.App.Controls.WorldMaps;

/// <summary>How many elements a square's maps give of the resources shown (D653).</summary>
/// <param name="X">The square's x.</param>
/// <param name="Y">The square's y.</param>
/// <param name="Count">How many elements; 0 for a map never seen whose elements the host cannot tell.</param>
/// <param name="IsSeen">Whether a bot saw it, rather than foretold.</param>
internal sealed record WorldMapStockMark(int X, int Y, int Count, bool IsSeen);
