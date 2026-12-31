using D3B.Bot.Activities;
using D3B.Bot.Characters;

namespace D3B.Bot.Ledgers;

/// <summary>Kamas a character received or spent, as the server told it (D741).</summary>
/// <param name="Key">What tells it from every other: noted twice, it is kept once.</param>
/// <param name="At">When.</param>
/// <param name="Character">Whose.</param>
/// <param name="ServerId">The game server it plays on.</param>
/// <param name="Nature">What moved them.</param>
/// <param name="Amount">The kamas, negative when spent.</param>
public sealed record KamasOperation(string Key, DateTimeOffset At, CharacterKey Character, int ServerId, KamasNature Nature, long Amount)
{
    /// <summary>What starts the key of an operation the game's own history of the sales tells, which may have been noted as it happened (D754).</summary>
    public const string RecalledPrefix = "history-";

    /// <summary>Gets whether the game's history tells it, maybe again.</summary>
    public bool IsRecalled => Key.StartsWith(RecalledPrefix, StringComparison.Ordinal);

    /// <summary>Gets what the purse holds after it, or <see langword="null"/> when the kamas went elsewhere, as a sale's.</summary>
    public long? Purse { get; init; }

    /// <summary>Gets the item bought, sold or put on sale.</summary>
    public int? ItemId { get; init; }

    /// <summary>Gets how many of it, or how many fights.</summary>
    public long Quantity { get; init; }

    /// <summary>Gets the character exchanged with.</summary>
    public long? PartnerId { get; init; }

    /// <summary>Gets whether the server told what it was; else D3B deduced it from what came just before.</summary>
    public bool IsSeen { get; init; } = true;

    /// <summary>Gets the run of the character it happened in.</summary>
    public ActivityRun? Run { get; init; }
}
