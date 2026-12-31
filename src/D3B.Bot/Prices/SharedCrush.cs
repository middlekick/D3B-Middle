namespace D3B.Bot.Prices;

/// <summary>What coefficient others crushed an item at, once they agree (D720).</summary>
/// <param name="Percent">The coefficient, in percent.</param>
/// <param name="At">When the last of them crushed it.</param>
/// <param name="Sources">How many said it.</param>
public readonly record struct SharedCrush(double Percent, DateTimeOffset At, int Sources);
