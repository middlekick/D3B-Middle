namespace D3B.Storage.Stocks;

/// <summary>What the characters of a server owned at the end of a day, and why it changed since the one before (D748).</summary>
public sealed class KeptWealth
{
    /// <summary>Gets the day, by the computer's clock.</summary>
    public DateOnly Day { get; init; }

    /// <summary>Gets the game server.</summary>
    public int ServerId { get; init; }

    /// <summary>Gets or sets the kamas.</summary>
    public long Kamas { get; set; }

    /// <summary>Gets or sets what the objects were worth.</summary>
    public long Stocks { get; set; }

    /// <summary>Gets or sets what the lots on sale were worth.</summary>
    public long Lots { get; set; }

    /// <summary>Gets or sets what the prices alone changed since the day kept before.</summary>
    public long PriceEffect { get; set; }

    /// <summary>Gets or sets what was owned then without D3B knowing: a place opened for the first time, an item that had no price.</summary>
    public long Found { get; set; }

    /// <summary>Gets or sets the change since the day kept before, or <see langword="null"/> for the first.</summary>
    public long? Change { get; set; }

    /// <summary>Gets or sets what the next day is compared with, as JSON; empty once it was.</summary>
    public string Detail { get; set; } = "";

    /// <summary>Gets the whole.</summary>
    public long Total => Kamas + Stocks + Lots;

    /// <summary>Gets what was really gained or lost: the change, less the prices' part and what was only found.</summary>
    public long? Gained => Change - PriceEffect - Found;
}
