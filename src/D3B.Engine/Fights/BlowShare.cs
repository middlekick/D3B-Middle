namespace D3B.Engine.Fights;

/// <summary>A share of the damage a fighter receives of some blows only, such as half of those from a distance (D692).</summary>
/// <param name="Share">The share, in percent.</param>
/// <param name="On">The blows it is taken of.</param>
public readonly record struct BlowShare(int Share, BlowTriggers On);
