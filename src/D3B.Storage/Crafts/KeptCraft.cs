namespace D3B.Storage.Crafts;

/// <summary>A craft, as the database keeps it (D786).</summary>
public sealed class KeptCraft
{
    /// <summary>Gets its number, in the order they were made.</summary>
    public int Id { get; init; }

    /// <summary>Gets the account.</summary>
    public long AccountId { get; init; }

    /// <summary>Gets the character.</summary>
    public long CharacterId { get; init; }

    /// <summary>Gets the game server, 0 for one D3B did not see chosen.</summary>
    public int ServerId { get; init; }

    /// <summary>Gets the item.</summary>
    public int ItemId { get; init; }

    /// <summary>Gets how many were made.</summary>
    public int Count { get; init; }

    /// <summary>Gets the profession that learned of it, 0 when none did.</summary>
    public int JobId { get; init; }

    /// <summary>Gets its level before.</summary>
    public int JobLevel { get; init; }

    /// <summary>Gets what it learned.</summary>
    public long Experience { get; init; }

    /// <summary>Gets when.</summary>
    public DateTimeOffset At { get; init; }
}
