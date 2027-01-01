namespace D3B.App.Hosting;

/// <summary>From when a price that moves, or a lot that waits, is told (D785).</summary>
/// <param name="Percent">How far a price must be from its usual one, in percent.</param>
/// <param name="Days">How many days a lot has been on sale.</param>
internal sealed record MarketWatch(int Percent = 20, int Days = 7);
