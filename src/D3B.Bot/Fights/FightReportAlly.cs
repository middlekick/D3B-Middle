namespace D3B.Bot.Fights;

/// <summary>A fighter of the character's team as its fight ended (D803).</summary>
/// <param name="FighterId">Its id: a character's own.</param>
/// <param name="MonsterId">What monster it is, for a companion, or null for a player.</param>
/// <param name="MaxLife">Its whole life as the fight ended.</param>
public sealed record FightReportAlly(long FighterId, int? MonsterId, int MaxLife)
{
    /// <summary>Gets the round it died at, or null when it stood to the end, or left.</summary>
    public int? DiedOn { get; init; }

    /// <summary>Gets the monster whose blow was its last, or null when it stands or no monster's was.</summary>
    public int? KilledBy { get; init; }
}
