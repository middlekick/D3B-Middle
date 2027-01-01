namespace D3B.Bot.Fights;

/// <summary>What a fighter of the team lost in a round to one kind of striker (D803).</summary>
/// <param name="Round">The fight's round.</param>
/// <param name="MonsterId">What monster struck, or null when it is none, or is not known.</param>
/// <param name="TargetId">Who lost the life.</param>
/// <param name="Loss">The life lost.</param>
public sealed record FightReportLoss(int Round, int? MonsterId, long TargetId, int Loss);
