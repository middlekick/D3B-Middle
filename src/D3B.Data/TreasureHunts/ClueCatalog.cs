using MemoryPack;

namespace D3B.Data.TreasureHunts;

/// <summary>The clues of the treasure hunts, by id (D658).</summary>
[MemoryPackable]
public sealed partial class ClueCatalog
{
    /// <summary>The name of the pack's entry.</summary>
    public const string EntryName = "treasurehunts/clues";

    /// <summary>Gets the clues, in ascending order of id.</summary>
    public ReadOnlyMemory<Clue> Clues { get; }

    /// <summary>Initializes a new instance of the <see cref="ClueCatalog"/> class.</summary>
    /// <param name="clues">The clues, in ascending order of id.</param>
    /// <exception cref="ArgumentException">The clues are out of order.</exception>
    [MemoryPackConstructor]
    public ClueCatalog(ReadOnlyMemory<Clue> clues)
    {
        Tables.CheckAscending(clues.Span, static clue => clue.Id, nameof(clues));

        Clues = clues;
    }

    /// <summary>Finds a clue.</summary>
    /// <param name="id">Its id.</param>
    /// <param name="clue">The clue.</param>
    /// <returns>Whether the client's table holds it.</returns>
    public bool TryGetClue(int id, out Clue clue)
    {
        return Tables.TryFind(Clues.Span, id, static clue => clue.Id, out clue);
    }
}
