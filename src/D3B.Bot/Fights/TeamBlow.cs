namespace D3B.Bot.Fights;

/// <summary>A blow the character's team took (D803).</summary>
/// <param name="Round">The fight's round.</param>
/// <param name="SourceId">Who struck.</param>
/// <param name="TargetId">Who lost life: a fighter of the team no one summoned.</param>
/// <param name="Loss">The life lost.</param>
public readonly record struct TeamBlow(int Round, long SourceId, long TargetId, int Loss);
