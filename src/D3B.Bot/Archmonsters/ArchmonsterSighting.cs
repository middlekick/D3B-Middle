namespace D3B.Bot.Archmonsters;

/// <summary>Where and when an archmonster was last seen (D710).</summary>
/// <param name="MonsterId">The archmonster.</param>
/// <param name="MapId">The map.</param>
/// <param name="At">When.</param>
/// <param name="GroupLevel">The highest level of its group, which the soul stone must capture.</param>
/// <param name="GroupSize">How many monsters its group counts.</param>
public sealed record ArchmonsterSighting(int MonsterId, long MapId, DateTimeOffset At, int GroupLevel, int GroupSize);
