using System.Collections.Concurrent;

namespace D3B.Bot.Archmonsters;

/// <summary>Where each archmonster was last seen by any session of the host, whatever it was doing: one per host, which the storage keeps (D710).</summary>
/// <remarks>The bot does not know the game server: an account playing on two servers mixes what it saw on both.</remarks>
public sealed class ArchmonsterSightings
{
    private readonly ConcurrentDictionary<int, ArchmonsterSighting> _seen = new();

    /// <summary>Raised when an archmonster is seen. Raised on the connection's thread: a handler must not wait.</summary>
    public event Action<ArchmonsterSighting>? Seen;

    /// <summary>Notes that an archmonster is seen.</summary>
    /// <param name="sighting">Where and when.</param>
    public void Note(ArchmonsterSighting sighting)
    {
        Remember(sighting);
        Seen?.Invoke(sighting);
    }

    /// <summary>Takes back what the database kept, without raising <see cref="Seen"/>; a later sighting stands.</summary>
    /// <param name="sighting">Where and when.</param>
    public void Remember(ArchmonsterSighting sighting)
    {
        ArgumentNullException.ThrowIfNull(sighting);

        _seen.AddOrUpdate(sighting.MonsterId, sighting, (_, known) => known.At > sighting.At ? known : sighting);
    }

    /// <summary>Gets where an archmonster was last seen.</summary>
    /// <param name="monsterId">The archmonster.</param>
    /// <returns>Where and when; null when it never was.</returns>
    public ArchmonsterSighting? LastOf(int monsterId)
    {
        return _seen.GetValueOrDefault(monsterId);
    }
}
