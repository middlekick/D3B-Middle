using D3B.Bot.Characters;
using D3B.Bot.Ledgers;

namespace D3B.Storage.Ledgers;

/// <summary>Kamas a character received or spent, as D3B keeps them (D741).</summary>
public sealed class KeptOperation
{
    /// <summary>Gets the operation's identifier in the database.</summary>
    public int Id { get; init; }

    /// <summary>Gets what tells it from every other: the database takes a key once.</summary>
    public string Key { get; init; } = "";

    /// <summary>Gets or sets when it happened; the last of them for fights kept together.</summary>
    public DateTimeOffset At { get; set; }

    /// <summary>Gets the character's account.</summary>
    public long AccountId { get; init; }

    /// <summary>Gets the character.</summary>
    public long CharacterId { get; init; }

    /// <summary>Gets the game server, 0 when it was not known.</summary>
    public int ServerId { get; init; }

    /// <summary>Gets the run it happened in, if one went on.</summary>
    public int? RunId { get; init; }

    /// <summary>Gets what moved the kamas.</summary>
    public KamasNature Nature { get; init; }

    /// <summary>Gets the item bought, sold or put on sale.</summary>
    public int? ItemId { get; init; }

    /// <summary>Gets or sets how many of the item, or how many fights.</summary>
    public long Quantity { get; set; }

    /// <summary>Gets or sets the kamas, negative when spent.</summary>
    public long Amount { get; set; }

    /// <summary>Gets or sets what the purse held after it, or <see langword="null"/> when it was not the purse's, as a sale.</summary>
    public long? Purse { get; set; }

    /// <summary>Gets the character exchanged with.</summary>
    public long? PartnerId { get; init; }

    /// <summary>Gets whether the server told what it was, else D3B deduced it.</summary>
    public bool IsSeen { get; init; } = true;

    /// <summary>Gets whose it is.</summary>
    public CharacterKey Character => new(AccountId, CharacterId);
}
