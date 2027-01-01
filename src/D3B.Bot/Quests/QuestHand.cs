using D3B.Bot.Characters;
using D3B.Bot.Localization;

namespace D3B.Bot.Quests;

/// <summary>A step the bot left to the player (D811).</summary>
/// <param name="Character">The character.</param>
/// <param name="Name">Its name then.</param>
/// <param name="QuestId">The quest.</param>
/// <param name="ObjectiveId">The objective; 0 for a quest the bot could not take.</param>
/// <param name="Reason">What stopped the bot.</param>
/// <param name="At">When it was first left.</param>
public sealed record QuestHand(CharacterKey Character, string Name, int QuestId, int ObjectiveId, GameText Reason, DateTimeOffset At)
{
    /// <summary>Gets when it was done, by what the server says or by the player's word; <see langword="null"/> while it waits.</summary>
    public DateTimeOffset? DoneAt { get; init; }

    /// <summary>Gets whether it waits for the player.</summary>
    public bool IsOpen => DoneAt is null;
}
