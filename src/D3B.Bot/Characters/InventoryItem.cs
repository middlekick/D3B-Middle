using System.Collections.Immutable;

namespace D3B.Bot.Characters;

/// <summary>A stack of objects the character carries: an item of its inventory.</summary>
/// <param name="Uid">The stack's own id, which the requests moving it name.</param>
/// <param name="ItemId">The item's id in the client's tables (D29).</param>
/// <param name="Quantity">How many objects the stack holds.</param>
/// <param name="Position">Where the stack is: <see cref="NotWorn"/>, or where it is worn.</param>
public sealed record InventoryItem(int Uid, int ItemId, int Quantity, int Position)
{
    /// <summary>The position of a stack that is not worn, as every stack obtained or put in the bank is, in the captures.</summary>
    public const int NotWorn = 63;

    /// <summary>The position of the weapon worn: of the 75 inventories captured, the 63 holding a worn weapon held it there, and nothing else (D218).</summary>
    public const int Weapon = 1;

    /// <summary>The position of the fight consumable, where a capture net or a soul stone is worn, one stack at a time, as measured on the client 3.7.14.18 (D565).</summary>
    public const int FightConsumable = 31;

    /// <summary>Gets whether the stack is worn: the inventory lists the worn objects first, one of each, at other positions.</summary>
    public bool IsWorn => Position != NotWorn;

    /// <summary>Gets what the item was rolled at, by effect id: the effects of one value only (D670).</summary>
    public ImmutableSortedDictionary<int, int> Effects { get; init; } = ImmutableSortedDictionary<int, int>.Empty;

    /// <summary>Gets the monsters whose souls the stack holds, a filled soul stone's: one by soul, by their ids in the client's table (D709).</summary>
    public ImmutableArray<int> Souls { get; init; } = [];
}
