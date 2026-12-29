using System.Collections.Immutable;

namespace D3B.Bot.Quests;

/// <summary>Where the quests' activity is, which the quests' page shows (D662).</summary>
public sealed record QuestAgenda
{
    /// <summary>Gets the quest under way; 0 for none.</summary>
    public int QuestId { get; init; }

    /// <summary>Gets the objective under way; 0 while the quest is being taken.</summary>
    public int ObjectiveId { get; init; }

    /// <summary>Gets whether the activity waits for the player.</summary>
    public bool IsWaiting { get; init; }

    /// <summary>Gets the quests that follow, in the order they are done, what each asks for first before it.</summary>
    public ImmutableArray<int> Next { get; init; } = [];

    /// <summary>Gets the quests set aside, with what stopped each.</summary>
    public ImmutableArray<QuestBlock> Blocked { get; init; } = [];

    /// <summary>Gets the page of the guide read for the quest under way; null when none was.</summary>
    public GuidePage? Guide { get; init; }
}
