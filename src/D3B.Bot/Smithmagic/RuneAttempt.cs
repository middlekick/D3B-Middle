using System.Collections.Immutable;

namespace D3B.Bot.Smithmagic;

/// <summary>A rune put on an item, by hand or not, whether it passed or not (D815).</summary>
/// <param name="ServerId">The game server, 0 when D3B did not see it chosen.</param>
/// <param name="ItemId">The item.</param>
/// <param name="Uid">The item's own id in the bags, which tells it from another of the same kind.</param>
/// <param name="RuneId">The rune, 0 when none was seen leaving the bags.</param>
/// <param name="At">When.</param>
/// <param name="Before">The item's lines before, by effect.</param>
/// <param name="After">Its lines after.</param>
/// <param name="Price">The rune's average price then, 0 when none was known.</param>
public sealed record RuneAttempt(int ServerId, int ItemId, int Uid, int RuneId, DateTimeOffset At, ImmutableSortedDictionary<int, int> Before, ImmutableSortedDictionary<int, int> After, long Price)
{
    /// <summary>Gets what the server said of the item's pool, unread until a capture tells what it means (D817).</summary>
    public int Pool { get; init; }

    /// <summary>Gets the power the server said, as unread.</summary>
    public double Power { get; init; }

    /// <summary>Lists the lines that changed.</summary>
    /// <returns>Each effect, and how much it gained, or lost when negative.</returns>
    public IReadOnlyList<(int EffectId, int Change)> Changes()
    {
        return [.. Before.Keys.Union(After.Keys).Select(effect => (effect, After.GetValueOrDefault(effect) - Before.GetValueOrDefault(effect))).Where(line => line.Item2 is not 0)];
    }
}
