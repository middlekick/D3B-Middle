using System.Collections.Immutable;

namespace D3B.Bot.Smithmagic;

/// <summary>An item crushed, by the bot or by hand (D718).</summary>
/// <param name="ServerId">The game server, 0 when D3B did not see it chosen.</param>
/// <param name="ItemId">The item.</param>
/// <param name="Level">Its level.</param>
/// <param name="At">When.</param>
/// <param name="Count">How many of it.</param>
/// <param name="Lines">Its lines, by effect.</param>
/// <param name="Least">The least coefficient the server said, in percent, or <see langword="null"/> when what it said could not be read.</param>
/// <param name="Most">The most.</param>
/// <param name="Runes">The runes it gave, by item.</param>
/// <param name="Worth">What the runes were worth then.</param>
/// <param name="Price">What the item was worth then, 0 when no price was known.</param>
public sealed record Crush(int ServerId, int ItemId, int Level, DateTimeOffset At, int Count, ImmutableSortedDictionary<int, int> Lines, double? Least, double? Most, ImmutableSortedDictionary<int, int> Runes, long Worth, long Price)
{
    /// <summary>Gets the coefficient, the middle of the two, in percent; <see langword="null"/> when it could not be read.</summary>
    public double? Percent => (Least + Most) / 2;

    /// <summary>Gets what crushing it brought; <see langword="null"/> when the item had no known price.</summary>
    public long? Gain => Price > 0 ? Worth - Price : null;
}
