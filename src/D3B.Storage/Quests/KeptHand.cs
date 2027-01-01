using D3B.Storage.Runs;

namespace D3B.Storage.Quests;

/// <summary>A step left to the player, as the database keeps it (D811).</summary>
public sealed class KeptHand
{
    /// <summary>Gets the account.</summary>
    public long AccountId { get; init; }

    /// <summary>Gets the character.</summary>
    public long CharacterId { get; init; }

    /// <summary>Gets the quest.</summary>
    public int QuestId { get; init; }

    /// <summary>Gets the objective; 0 for a quest the bot could not take.</summary>
    public int ObjectiveId { get; init; }

    /// <summary>Gets the character's name then.</summary>
    public string Name { get; init; } = "";

    /// <summary>Gets what stopped the bot.</summary>
    public RunReason? Reason { get; init; }

    /// <summary>Gets when it was first left.</summary>
    public DateTimeOffset At { get; init; }

    /// <summary>Gets when it was done; <see langword="null"/> while it waits.</summary>
    public DateTimeOffset? DoneAt { get; init; }
}
