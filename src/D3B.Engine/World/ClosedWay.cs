using D3B.Engine.Criteria;

namespace D3B.Engine.World;

/// <summary>The first passage of the world shut to a character on the way to maps no open way leads to (D766).</summary>
/// <param name="MapId">The map the passage leaves.</param>
/// <param name="Criterion">What the game asks for to go through; <see langword="null"/> when the maps beyond are for subscribers.</param>
/// <param name="Answer">What the character's facts answer: <see cref="CriterionAnswer.Unknown"/> for a condition D3B cannot read.</param>
public sealed record ClosedWay(long MapId, Criterion? Criterion, CriterionAnswer Answer);
