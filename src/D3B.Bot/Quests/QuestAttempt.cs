using D3B.Bot.Fighting;

namespace D3B.Bot.Quests;

/// <summary>What the bot tried for one objective of a quest, or to start one, so that it tries nothing twice and gives up in the end (D645).</summary>
internal sealed class QuestAttempt
{
    /// <summary>Gets the quest.</summary>
    public int QuestId { get; }

    /// <summary>Gets the objective; 0 while the quest is being started.</summary>
    public int ObjectiveId { get; }

    /// <summary>Gets the maps gone through, or that no journey reached.</summary>
    public HashSet<long> Visited { get; } = [];

    /// <summary>Gets the replies given, by the question they answered.</summary>
    public HashSet<(int? MessageId, int ReplyId)> Replies { get; } = [];

    /// <summary>Gets the NPCs of the current map talked to, by their actors.</summary>
    public HashSet<(long MapId, int ActorId)> Met { get; } = [];

    /// <summary>Gets the elements used.</summary>
    public HashSet<int> Used { get; } = [];

    /// <summary>Gets or sets the journeys failed in a row.</summary>
    public int FailedJourneys { get; set; }

    /// <summary>Gets or sets how many times its NPC was talked to.</summary>
    public int Talks { get; set; }

    /// <summary>Gets or sets the fights lost.</summary>
    public int Lost { get; set; }

    /// <summary>Gets or sets the hunt for its monster, once begun.</summary>
    public FightActivity? Hunt { get; set; }

    /// <summary>Gets or sets when the hunt began.</summary>
    public DateTimeOffset HuntSince { get; set; }

    /// <summary>Initializes a new instance of the <see cref="QuestAttempt"/> class.</summary>
    /// <param name="questId">The quest.</param>
    /// <param name="objectiveId">The objective; 0 while the quest is being started.</param>
    public QuestAttempt(int questId, int objectiveId)
    {
        QuestId = questId;
        ObjectiveId = objectiveId;
    }
}
