using System.Collections.Immutable;

namespace D3B.Bot.Crafting;

/// <summary>Every craft seen, the oldest first (D786). One per host.</summary>
public sealed class CraftBook
{
    private ImmutableList<CraftMade> _all = [];

    /// <summary>Raised when something is crafted. Raised on the connection's thread: a handler must not wait.</summary>
    public event Action<CraftMade>? Made;

    /// <summary>Gets them all, the oldest first.</summary>
    public IReadOnlyList<CraftMade> All => _all;

    /// <summary>Notes a craft.</summary>
    /// <param name="craft">The craft.</param>
    public void Note(CraftMade craft)
    {
        Remember([craft]);
        Made?.Invoke(craft);
    }

    /// <summary>Takes back crafts, such as those the database kept, without raising <see cref="Made"/>.</summary>
    /// <param name="crafts">Them, the oldest first.</param>
    public void Remember(IEnumerable<CraftMade> crafts)
    {
        ImmutableInterlocked.Update(ref _all, (all, more) => all.AddRange(more), crafts);
    }

    /// <summary>Tells how much of <see cref="JobLearning.OfCraft"/> an item's last craft really gave.</summary>
    /// <param name="itemId">The item.</param>
    /// <param name="itemLevel">Its level.</param>
    /// <returns>The share, or <see langword="null"/> while none taught a profession anything.</returns>
    public double? ShareOf(int itemId, int itemLevel)
    {
        return _all.FindLast(craft => craft.ItemId == itemId && craft.Experience > 0) is { } last && JobLearning.OfCraft(itemLevel, last.JobLevel) is > 0 and var expected
            ? last.Experience / (double)last.Count / expected
            : null;
    }
}
