namespace D3B.Storage.Smithmagic;

/// <summary>An item crushed, as the database keeps it (D718).</summary>
public sealed class KeptCrush
{
    /// <summary>Gets its number, in the order they were crushed.</summary>
    public int Id { get; init; }

    /// <summary>Gets the game server, 0 for one D3B did not see chosen.</summary>
    public int ServerId { get; init; }

    /// <summary>Gets the item.</summary>
    public int ItemId { get; init; }

    /// <summary>Gets its level.</summary>
    public int Level { get; init; }

    /// <summary>Gets when.</summary>
    public DateTimeOffset At { get; init; }

    /// <summary>Gets how many of it.</summary>
    public int Count { get; init; }

    /// <summary>Gets its lines, as a JSON object from the effect to its value.</summary>
    public string Lines { get; init; } = "{}";

    /// <summary>Gets the least coefficient, in percent, or <see langword="null"/> when it could not be read.</summary>
    public double? Least { get; init; }

    /// <summary>Gets the most.</summary>
    public double? Most { get; init; }

    /// <summary>Gets the runes it gave, as a JSON object from the item to how many.</summary>
    public string Runes { get; init; } = "{}";

    /// <summary>Gets what the runes were worth then.</summary>
    public long Worth { get; init; }

    /// <summary>Gets what the item was worth then, 0 when no price was known.</summary>
    public long Price { get; init; }
}
