namespace D3B.Storage.Smithmagic;

/// <summary>A rune put on an item, as the database keeps it (D815).</summary>
public sealed class KeptRune
{
    /// <summary>Gets its number, in the order they were put.</summary>
    public int Id { get; init; }

    /// <summary>Gets the game server, 0 for one D3B did not see chosen.</summary>
    public int ServerId { get; init; }

    /// <summary>Gets the item.</summary>
    public int ItemId { get; init; }

    /// <summary>Gets the item's own id in the bags.</summary>
    public int Uid { get; init; }

    /// <summary>Gets the rune, 0 when it was not seen.</summary>
    public int RuneId { get; init; }

    /// <summary>Gets when.</summary>
    public DateTimeOffset At { get; init; }

    /// <summary>Gets the item's lines before, as a JSON object from the effect to its value.</summary>
    public string Before { get; init; } = "{}";

    /// <summary>Gets its lines after.</summary>
    public string After { get; init; } = "{}";

    /// <summary>Gets what the rune was worth then, 0 when no price was known.</summary>
    public long Price { get; init; }

    /// <summary>Gets what the server said of the pool.</summary>
    public int Pool { get; init; }

    /// <summary>Gets the power the server said.</summary>
    public double Power { get; init; }
}
