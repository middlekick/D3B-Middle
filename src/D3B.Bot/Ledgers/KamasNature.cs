namespace D3B.Bot.Ledgers;

/// <summary>What moved a character's kamas (D741). Kept by its number: a new one goes at the end.</summary>
public enum KamasNature
{
    /// <summary>The purse moved and nothing seen says why.</summary>
    Unexplained = 0,

    /// <summary>The purse as the ledger first saw it: nothing moved.</summary>
    Opening = 1,

    /// <summary>The purse moved between two connections D3B took.</summary>
    Away = 2,

    /// <summary>Fights won.</summary>
    Fight = 3,

    /// <summary>A quest finished.</summary>
    Quest = 4,

    /// <summary>A reward claimed, such as an achievement's: the game tells the gain, not what for.</summary>
    Reward = 5,

    /// <summary>A lot sold at an auction house, paid to the bank.</summary>
    Sale = 6,

    /// <summary>A lot bought at an auction house.</summary>
    Purchase = 7,

    /// <summary>The tax of a lot put on sale.</summary>
    SaleTax = 8,

    /// <summary>A travel paid for, a zaap's or alike.</summary>
    Travel = 9,

    /// <summary>What an NPC asked.</summary>
    Npc = 10,

    /// <summary>An exchange with another player.</summary>
    Exchange = 11,

    /// <summary>An exchange between two characters D3B knows: nothing is gained nor lost.</summary>
    OwnExchange = 12,

    /// <summary>Kamas put in or taken from a bank or a chest.</summary>
    Storage = 13,

    /// <summary>A lot that came back unsold: no kamas move, its tax was paid as it went on sale (D754).</summary>
    Unsold = 14,
}
