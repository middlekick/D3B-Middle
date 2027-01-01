namespace D3B.Bot.Fights;

/// <summary>A fighter of the other team as the fight ended (D803).</summary>
/// <param name="MonsterId">What monster it is, or null for a player.</param>
/// <param name="IsAlive">Whether it still stood.</param>
/// <param name="Life">The life it had left.</param>
/// <param name="MaxLife">Its whole life.</param>
public sealed record FightReportFoe(int? MonsterId, bool IsAlive, int Life, int MaxLife);
