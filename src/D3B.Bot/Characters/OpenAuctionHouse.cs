using System.Collections.Immutable;

namespace D3B.Bot.Characters;

/// <summary>The auction house the character is in, from the server's opening it to its end (D642).</summary>
/// <param name="NpcActorId">The actor the house's actions name, such as the one that turns it to sell.</param>
/// <param name="MaxLevel">The highest level of the items it takes.</param>
/// <param name="ItemTypes">The types of items it takes.</param>
/// <param name="LotSizes">The sizes of the lots it sells, which its prices follow in order.</param>
/// <param name="IsSelling">Whether it is turned to sell, rather than to buy as it opens.</param>
public sealed record OpenAuctionHouse(int NpcActorId, int MaxLevel, ImmutableHashSet<int> ItemTypes, ImmutableArray<int> LotSizes, bool IsSelling);
