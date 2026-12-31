namespace D3B.Storage.Stocks;

/// <summary>What was owned at the end of each day, as the app shows it (D748).</summary>
public sealed class WealthBook
{
    private Snapshot _now = new([], 0);

    /// <summary>Gets the days, the first first.</summary>
    public IReadOnlyList<KeptWealth> Days => Volatile.Read(ref _now).Days;

    /// <summary>Gets a number each change raises.</summary>
    public int Version => Volatile.Read(ref _now).Version;

    /// <summary>Shows the days read again.</summary>
    /// <param name="days">The days, no longer changed after.</param>
    internal void Show(IEnumerable<KeptWealth> days)
    {
        Volatile.Write(ref _now, new Snapshot([.. days.OrderBy(day => day.Day)], _now.Version + 1));
    }

    private sealed record Snapshot(IReadOnlyList<KeptWealth> Days, int Version);
}
