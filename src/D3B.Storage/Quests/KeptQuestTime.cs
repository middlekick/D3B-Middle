using D3B.Bot.Quests;

namespace D3B.Storage.Quests;

/// <summary>How long a quest's step took, as the database keeps it (D812).</summary>
public sealed class KeptQuestTime
{
    /// <summary>Gets its number, in the order they were measured.</summary>
    public int Id { get; init; }

    /// <summary>Gets what the step was.</summary>
    public QuestStepKind Kind { get; init; }

    /// <summary>Gets how long it took.</summary>
    public int Seconds { get; init; }

    /// <summary>Gets when it was met.</summary>
    public DateTimeOffset At { get; init; }
}
