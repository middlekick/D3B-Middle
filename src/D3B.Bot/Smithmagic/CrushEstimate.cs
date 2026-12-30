using System.Collections.Immutable;

namespace D3B.Bot.Smithmagic;

/// <summary>What crushing an item gives at a coefficient of 100 % (D690).</summary>
/// <param name="Focus">The effect to focus on, or <see langword="null"/> when crushing without focus gives more.</param>
/// <param name="Runes">The runes it gives, the dearest first.</param>
/// <param name="Worth">What they are worth at the average prices.</param>
public sealed record CrushEstimate(int? Focus, ImmutableArray<CrushRune> Runes, double Worth)
{
    /// <summary>Gets the coefficient from which crushing pays, in percent.</summary>
    /// <param name="cost">What the item costs.</param>
    /// <returns>The coefficient.</returns>
    public double BreakEven(long cost)
    {
        return Worth > 0 ? 100 * cost / Worth : double.PositiveInfinity;
    }
}
