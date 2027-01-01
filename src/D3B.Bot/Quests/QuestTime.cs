namespace D3B.Bot.Quests;

/// <summary>How long a step took the bot, from its first move for it to the server's word that it is met (D812).</summary>
/// <param name="Kind">What the step was.</param>
/// <param name="Seconds">How long.</param>
/// <param name="At">When it was met.</param>
public sealed record QuestTime(QuestStepKind Kind, int Seconds, DateTimeOffset At);
