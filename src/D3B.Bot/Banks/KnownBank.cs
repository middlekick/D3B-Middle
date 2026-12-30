using System.Collections.Frozen;

namespace D3B.Bot.Banks;

/// <summary>What an account's bank held when a bot last read it (D623).</summary>
/// <param name="Items">How many of each item, by item.</param>
/// <param name="At">When.</param>
public sealed record KnownBank(FrozenDictionary<int, long> Items, DateTimeOffset At)
{
    /// <summary>Gets how many souls of each monster its filled soul stones held, by monster (D709).</summary>
    public FrozenDictionary<int, long> Souls { get; init; } = FrozenDictionary<int, long>.Empty;
}
