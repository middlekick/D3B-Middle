using MemoryPack;

namespace D3B.Data.Items;

/// <summary>The characteristics the equipments may be rolled with, those the smithmagic runes give (D670), and the monsters whose souls the items are (D709).</summary>
[MemoryPackable]
public sealed partial class ItemLineCatalog
{
    /// <summary>The name of the pack's entry.</summary>
    public const string EntryName = "items/lines";

    /// <summary>The effect of an item that is a captured soul: its line's least and most are the monster's id.</summary>
    public const int SoulEffect = 4_058;

    /// <summary>Gets the lines, by item in ascending order, each item's in the client's order.</summary>
    public ReadOnlyMemory<ItemLine> Lines { get; }

    /// <summary>Initializes a new instance of the <see cref="ItemLineCatalog"/> class.</summary>
    /// <param name="lines">The lines, by item in ascending order.</param>
    /// <exception cref="ArgumentException">The lines are out of order.</exception>
    [MemoryPackConstructor]
    public ItemLineCatalog(ReadOnlyMemory<ItemLine> lines)
    {
        var span = lines.Span;

        for (var i = 1; i < span.Length; i++)
        {
            if (span[i].ItemId < span[i - 1].ItemId)
                throw new ArgumentException($"The lines of item {span[i].ItemId} follow those of item {span[i - 1].ItemId}.", nameof(lines));
        }

        Lines = lines;
    }

    /// <summary>Gets an item's lines.</summary>
    /// <param name="itemId">The item's id.</param>
    /// <returns>Its lines, none for an item without any.</returns>
    public ReadOnlySpan<ItemLine> LinesOf(int itemId)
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
