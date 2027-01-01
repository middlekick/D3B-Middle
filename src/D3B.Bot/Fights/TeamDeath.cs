namespace D3B.Bot.Fights;

/// <summary>A death in the character's team (D803).</summary>
/// <param name="Round">The fight's round.</param>
/// <param name="FighterId">Who died: a fighter of the team no one summoned.</param>
public readonly record struct TeamDeath(int Round, long FighterId);
