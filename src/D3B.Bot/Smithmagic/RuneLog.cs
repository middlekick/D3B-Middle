using System.Collections.Immutable;

namespace D3B.Bot.Smithmagic;

/// <summary>Every rune put on an item, the oldest first (D815). One per host.</summary>
public sealed class RuneLog
{
    private ImmutableList<RuneAttempt> _all = [];

    /// <summary>Raised when a rune is put. Raised on the connection's thread: a handler must not wait.</summary>
    public event Action<RuneAttempt>? Put;

    /// <summary>Gets them all, the oldest first.</summary>
    public IReadOnlyList<RuneAttempt> All => _all;

    /// <summary>Notes a rune put.</summary>
    /// <param name="attempt">It.</param>
    public void Note(RuneAttempt attempt)
    {
        Remember([attempt]);
        Put?.Invoke(attempt);
    }

    /// <summary>Takes back runes put, such as those the database kept, without raising <see cref="Put"/>.</summary>
    /// <param name="attempts">Them, the oldest first.</param>
    public void Remember(IEnumerable<RuneAttempt> attempts)
    {
        ImmutableInterlocked.Update(ref _all, (all, more) => all.AddRange(more), attempts);
    }
}
