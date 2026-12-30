namespace D3B.Bot.Smithmagic;

/// <summary>A rune crushing gives (D690).</summary>
/// <param name="Rune">The rune.</param>
/// <param name="Count">How many on average, at a coefficient of 100 %.</param>
/// <param name="Worth">What they are worth at the average price.</param>
public readonly record struct CrushRune(Rune Rune, double Count, double Worth);
