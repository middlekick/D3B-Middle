using System.Collections.Immutable;

namespace D3B.Bot.Fights;

/// <summary>The fights told in detail: the defeats and the dungeons' (D803).</summary>
public sealed class FightReports
{
    private ImmutableDictionary<Guid, FightReport> _all = ImmutableDictionary<Guid, FightReport>.Empty;

    /// <summary>Gets the fights, by id.</summary>
    public ImmutableDictionary<Guid, FightReport> All => Volatile.Read(ref _all);

    /// <summary>Raised when a bot tells one, on its loop: a handler must be quick.</summary>
    public event Action<FightReport>? Noted;

    /// <summary>Keeps a fight that just ended and tells it.</summary>
    /// <param name="report">The fight.</param>
    public void Note(FightReport report)
    {
        Remember(report);
        Noted?.Invoke(report);
    }

    /// <summary>Keeps a fight read from the storage.</summary>
    /// <param name="report">The fight.</param>
    public void Remember(FightReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        ImmutableInterlocked.TryAdd(ref _all, report.Id, report);
    }
}
