using System.Collections.Immutable;

namespace D3B.Bot.Smithmagic;

/// <summary>Every item crushed, the oldest first: what each gave, and at which coefficient (D718). One per host.</summary>
public sealed class CrushBook
{
    private ImmutableList<Crush> _all = [];

    /// <summary>Raised when an item is crushed. Raised on the connection's thread: a handler must not wait.</summary>
    public event Action<Crush>? Crushed;

    /// <summary>Gets them all, the oldest first.</summary>
    public IReadOnlyList<Crush> All => _all;

    /// <summary>Notes an item crushed.</summary>
    /// <param name="crush">What it gave.</param>
    public void Note(Crush crush)
    {
        Remember([crush]);
        Crushed?.Invoke(crush);
    }

    /// <summary>Takes back items crushed, such as those the database kept, without raising <see cref="Crushed"/>.</summary>
    /// <param name="crushes">Them, the oldest first.</param>
    public void Remember(IEnumerable<Crush> crushes)
    {
        ImmutableInterlocked.Update(ref _all, (all, more) => all.AddRange(more), crushes);
    }
}
