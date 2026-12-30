using MemoryPack;

namespace D3B.Data.Jobs;

/// <summary>What the professions craft, and out of what (D684).</summary>
[MemoryPackable]
public sealed partial class RecipeCatalog
{
    /// <summary>The name of the pack's entry.</summary>
    public const string EntryName = "jobs/recipes";

    /// <summary>Gets the lines, by item in ascending order, each recipe's in the client's order.</summary>
    public ReadOnlyMemory<RecipeLine> Lines { get; }

    /// <summary>Initializes a new instance of the <see cref="RecipeCatalog"/> class.</summary>
    /// <param name="lines">The lines, by item in ascending order.</param>
    /// <exception cref="ArgumentException">The lines are out of order.</exception>
    [MemoryPackConstructor]
    public RecipeCatalog(ReadOnlyMemory<RecipeLine> lines)
    {
        var span = lines.Span;

        for (var i = 1; i < span.Length; i++)
        {
            if (span[i].ItemId < span[i - 1].ItemId)
                throw new ArgumentException($"The lines of item {span[i].ItemId} follow those of item {span[i - 1].ItemId}.", nameof(lines));
        }

        Lines = lines;
    }

    /// <summary>Gets what crafts an item.</summary>
    /// <param name="itemId">The item's id.</param>
    /// <returns>Its ingredients, none for an item no profession crafts.</returns>
    public ReadOnlySpan<RecipeLine> LinesOf(int itemId)
    {
        var span = Lines.Span;
        int low = 0, high = span.Length;

        while (low < high)
        {
            var middle = (low + high) / 2;

            if (span[middle].ItemId < itemId)
                low = middle + 1;
            else
                high = middle;
        }

        var end = low;

        while (end < span.Length && span[end].ItemId == itemId)
            end++;

        return span[low..end];
    }
}
