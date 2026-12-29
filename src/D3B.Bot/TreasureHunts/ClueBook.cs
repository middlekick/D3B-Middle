namespace D3B.Bot.TreasureHunts;

/// <summary>The maps the treasure hunts' clues were found on, each borne out by a stage dug right: one per host, which the storage keeps (D660).</summary>
/// <remarks>What finds again a clue whose graphics are not known, once the player flagged it by hand: on the same map alone.</remarks>
public sealed class ClueBook
{
    private readonly Lock _lock = new();
    private readonly HashSet<(int ClueId, long MapId)> _places = [];

    /// <summary>Raised when a clue is learned on a map it was not known on. Raised on the connection's thread: a handler must not wait.</summary>
    public event Action<int, long>? Learned;

    /// <summary>Learns that a map shows a clue.</summary>
    /// <param name="clueId">The clue.</param>
    /// <param name="mapId">The map.</param>
    public void Learn(int clueId, long mapId)
    {
        if (Remember(clueId, mapId))
            Learned?.Invoke(clueId, mapId);
    }

    /// <summary>Takes back what the database kept, without raising <see cref="Learned"/>.</summary>
    /// <param name="clueId">The clue.</param>
    /// <param name="mapId">The map.</param>
    /// <returns>Whether it was not known.</returns>
    public bool Remember(int clueId, long mapId)
    {
        lock (_lock)
            return _places.Add((clueId, mapId));
    }

    /// <summary>Tells whether a clue was found on a map.</summary>
    /// <param name="clueId">The clue.</param>
    /// <param name="mapId">The map.</param>
    /// <returns>Whether it was.</returns>
    public bool IsOn(int clueId, long mapId)
    {
        lock (_lock)
            return _places.Contains((clueId, mapId));
    }
}
