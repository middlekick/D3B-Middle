using System.Collections.Frozen;
using D3B.Bot.Banks;
using D3B.Bot.Characters;
using D3B.Bot.Interactives;
using D3B.Bot.Runtime;
using D3B.Data;
using D3B.Data.Items;
using D3B.Network.Relay;
using D3B.Protocol.Game;

namespace D3B.Bot.Auctions;

/// <summary>The auction house: going to the nearest one, opening it to sell, asking an item's prices and putting lots on sale (D642).</summary>
/// <remarks>
/// <para>
/// Measured on the owner's own visits of 2026-12-28, client 3.8.4.9: a house is an element of the maps the client's world map
/// marks with its hint, of an interactive of its own (<see cref="InteractiveOf"/>), used with skill 355. It opens to buy; the
/// action <see cref="SellAction"/> of its NPC, an actor that stands nowhere, ends that exchange and opens the sale in the same
/// millisecond. The server answers a sale 20 ms later.
/// </para>
/// <para>
/// The client leaves by itself, 1 to 178 ms after, an exchange the server ended without its asking (D81). As the bot turns the
/// house to sell, that leaving would close the sale just opened: it is withheld until the client showed the sale.
/// </para>
/// </remarks>
public static class AuctionHouses
{
    /// <summary>The skill that opens an auction house.</summary>
    public const int SkillId = 355;

    /// <summary>The NPC's action that turns an open house to sell.</summary>
    public const int SellAction = 5;

    /// <summary>The text of a sale refused because the character has as many lots on sale as the house lets it.</summary>
    public const int FullTextId = 67;

    /// <summary>What a house takes on a price asked or changed: every house of the captures says 2 % (D746).</summary>
    public const double Tax = 0.02;

    /// <summary>The most lots a character has on sale in one house, which text 67 said on 2026-12-28 (D642).</summary>
    public const int MostLots = 200;

    /// <summary>The type of the full soul stones, which no house is told of: two of them hold other souls, at other prices, under one item (D693).</summary>
    public const int FullSoulStoneType = 85;

    /// <summary>The category of the cosmetic items, in the client's tables.</summary>
    private const int CosmeticCategory = 5;

    // The types each house takes that the items' categories do not tell (D693): the creatures' as the server listed them on
    // 2026-12-29, the runes', souls' and cosmetics' by their names, those houses not read yet. A house open to sell lists its
    // types again, and an item it does not take stays in the bags.
    private static readonly FrozenSet<int> _runes = [26, 78, 189, 211, 233, 258, 262, 335, 336, 340, 341];
    private static readonly FrozenSet<int> _creatures = [18, 99, 121, 197, 206, 209, 301, 323, 326, 331, 332, 333];
    private static readonly FrozenSet<int> _souls = [83, 167, 309, 327, 328];
    private static readonly FrozenSet<int> _cosmetics = [222, 304, 306, 329, 330];

    /// <summary>Gets the picture the client's world map marks a house with.</summary>
    /// <param name="kind">The house.</param>
    /// <returns>The hint's graphic.</returns>
    public static int HintOf(AuctionHouseKind kind)
    {
        return kind switch
        {
            AuctionHouseKind.Consumables => 228,
            AuctionHouseKind.Equipment => 227,
            AuctionHouseKind.Runes => 220,
            AuctionHouseKind.Creatures => 218,
            AuctionHouseKind.Souls => 217,
            AuctionHouseKind.Cosmetics => 229,
            _ => 226,
        };
    }

    /// <summary>Gets the interactive the server names a house's element with.</summary>
    /// <param name="kind">The house.</param>
    /// <returns>The interactive's id.</returns>
    public static int InteractiveOf(AuctionHouseKind kind)
    {
        return kind switch
        {
            AuctionHouseKind.Consumables => 315,
            AuctionHouseKind.Equipment => 314,
            AuctionHouseKind.Runes => 318,
            AuctionHouseKind.Creatures => 319,
            AuctionHouseKind.Souls => 320,
            AuctionHouseKind.Cosmetics => 381,
            _ => 313,
        };
    }

    /// <summary>Finds the house a type of items is sold in.</summary>
    /// <param name="type">The type.</param>
    /// <returns>The house, or <see langword="null"/> for a type none takes.</returns>
    public static AuctionHouseKind? HouseOf(ItemType type)
    {
        return type.Id is FullSoulStoneType ? null
            : _runes.Contains(type.Id) ? AuctionHouseKind.Runes
            : _creatures.Contains(type.Id) ? AuctionHouseKind.Creatures
            : _souls.Contains(type.Id) ? AuctionHouseKind.Souls
            : type.CategoryId is CosmeticCategory || _cosmetics.Contains(type.Id) ? AuctionHouseKind.Cosmetics
            : type.CategoryId switch
            {
                (int)ItemCategory.Equipment => AuctionHouseKind.Equipment,
                (int)ItemCategory.Consumable => AuctionHouseKind.Consumables,
                (int)ItemCategory.Resource => AuctionHouseKind.Resources,
                _ => null,
            };
    }

    /// <summary>Finds the maps the client's world map marks each house on.</summary>
    /// <param name="tables">The game's tables.</param>
    /// <returns>The maps, by house.</returns>
    public static FrozenDictionary<AuctionHouseKind, FrozenSet<long>> MapsOf(GameTables tables)
    {
        ArgumentNullException.ThrowIfNull(tables);

        var hints = tables.Hints.Hints.ToArray();

        return Enum.GetValues<AuctionHouseKind>().ToFrozenDictionary(kind => kind, kind => hints.Where(hint => hint.Gfx == HintOf(kind)).Select(hint => hint.MapId).ToFrozenSet());
    }

    /// <summary>Goes to the nearest auction house and opens it to sell, within a behavior.</summary>
    /// <param name="context">The behavior's context.</param>
    /// <param name="kind">The house.</param>
    /// <param name="maps">The maps such a house stands on, from the pack's hints.</param>
    /// <param name="useZaaps">Whether the journey may teleport to a zaap.</param>
    /// <param name="cancellationToken">The behavior's token.</param>
    /// <returns>How it ended: <see cref="BankOutcome.Done"/> once the house is open to sell; <see cref="BankOutcome.NoBank"/> when none can be reached.</returns>
    public static async Task<BankOutcome> OpenAuctionSaleAsync(this BotContext context, AuctionHouseKind kind, IReadOnlySet<long> maps, bool useZaaps, CancellationToken cancellationToken)
    {
        var opened = await context.OpenAuctionAsync(kind, maps, useZaaps, cancellationToken).ConfigureAwait(false);

        return opened is BankOutcome.Done ? await TurnToSellAsync(context, cancellationToken).ConfigureAwait(false) : opened;
    }

    /// <summary>Goes to the nearest auction house and opens it to buy, within a behavior.</summary>
    /// <param name="context">The behavior's context.</param>
    /// <param name="kind">The house.</param>
    /// <param name="maps">The maps such a house stands on, from the pack's hints.</param>
    /// <param name="useZaaps">Whether the journey may teleport to a zaap.</param>
    /// <param name="cancellationToken">The behavior's token.</param>
    /// <returns>How it ended: <see cref="BankOutcome.Done"/> once the house is open; <see cref="BankOutcome.NoBank"/> when none can be reached.</returns>
    public static async Task<BankOutcome> OpenAuctionAsync(this BotContext context, AuctionHouseKind kind, IReadOnlySet<long> maps, bool useZaaps, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(maps);

        var reached = await context.GoToElementAsync(maps, state => Find(state, kind) is not null, useZaaps, cancellationToken).ConfigureAwait(false);

        if (reached is not BankOutcome.Done)
            return reached;

        if (Find(context.State, kind) is not { } element)
            return BankOutcome.NoBank;

        var opened = context.Expect((side, message, _) => side is RelayDirection.FromServer && message is AuctionHouseOpenedEvent or TextInformationEvent { Type: TextInformationType.Error });

        switch (await context.UseAsync(element.ElementId, SkillId, cancellationToken).ConfigureAwait(false))
        {
            case UseOutcome.Used:
                break;
            case UseOutcome.Busy:
                return BankOutcome.Busy;
            case UseOutcome.NoAnswer or UseOutcome.NotEnded:
                return BankOutcome.NoAnswer;
            default:
                return BankOutcome.Refused;
        }

        if (context.State.Auction is null)
        {
            switch (await opened.WaitAsync(context.Delays.Answer, cancellationToken).ConfigureAwait(false))
            {
                case null:
                    return BankOutcome.NoAnswer;
                case TextInformationEvent:
                    return BankOutcome.Refused;
            }
        }

        // The client shows the house before anything is asked of it.
        await Task.Delay(context.Delays.Display, context.Time, cancellationToken).ConfigureAwait(false);

        return BankOutcome.Done;
    }

    /// <summary>Asks which items of a type are on sale, the house open to buy, as the client does for a type ticked (D694).</summary>
    /// <param name="context">The behavior's context.</param>
    /// <param name="typeId">The type.</param>
    /// <param name="cancellationToken">The behavior's token.</param>
    /// <returns>The items' ids, or <see langword="null"/> when the house is not open to buy or never answered.</returns>
    public static async Task<IReadOnlyList<int>?> AskAuctionTypeAsync(this BotContext context, int typeId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (context.State.Auction is not { IsSelling: false })
            return null;

        var answered = context.Expect((side, message, _) => side is RelayDirection.FromServer && message is AuctionTypeEvent type && type.ItemTypeId == typeId);

        await context.SendAsync(new AuctionTypeRequest { ItemTypeId = typeId, IsOpen = true }, cancellationToken).ConfigureAwait(false);

        return (await answered.WaitAsync(context.Delays.Answer, cancellationToken).ConfigureAwait(false) as AuctionTypeEvent)?.ItemIds;
    }

    /// <summary>Opens an item's row, the house open to buy, once the row open before it is closed, as the client does (D694). What it sells at goes to the price book.</summary>
    /// <param name="context">The behavior's context.</param>
    /// <param name="itemId">The item.</param>
    /// <param name="openedId">The item whose row is open, or 0.</param>
    /// <param name="cancellationToken">The behavior's token.</param>
    /// <returns>What is on sale of it, or <see langword="null"/> when the house is not open to buy or never answered.</returns>
    public static async Task<AuctionOffersEvent?> OpenAuctionRowAsync(this BotContext context, int itemId, int openedId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (context.State.Auction is not { IsSelling: false })
            return null;

        if (openedId is not 0)
            await context.SendAsync(new AuctionOffersRequest { ItemId = openedId }, cancellationToken).ConfigureAwait(false);

        var answered = context.Expect((side, message, _) => side is RelayDirection.FromServer && message is AuctionOffersEvent offers && offers.ItemId == itemId);

        await context.SendAsync(new AuctionOffersRequest { ItemId = itemId, IsOpen = true }, cancellationToken).ConfigureAwait(false);

        return await answered.WaitAsync(context.Delays.Answer, cancellationToken).ConfigureAwait(false) as AuctionOffersEvent;
    }

    /// <summary>Buys a lot of the item whose row is open, the house open to buy (D701).</summary>
    /// <param name="context">The behavior's context.</param>
    /// <param name="lot">The lot, as the offer or its last change says it.</param>
    /// <param name="cancellationToken">The behavior's token.</param>
    /// <returns>How it ended, and what the offer's next lots sell at, or <see langword="null"/> when the server did not say.</returns>
    public static async Task<(AuctionPurchaseOutcome Outcome, IReadOnlyList<long>? Prices)> BuyLotAsync(this BotContext context, AuctionLot lot, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(lot.Size);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(lot.Price);

        if (context.State.Auction is not { IsSelling: false })
            return (AuctionPurchaseOutcome.Closed, null);

        // The offer's change comes before the purchase's end, in the same millisecond. Refused, two of the 52 measured, only the
        // end comes, with text 70.
        AuctionOfferChangedEvent? changed = null;

        var answered = context.Expect((side, message, _) =>
        {
            if (side is not RelayDirection.FromServer)
                return false;

            if (message is AuctionOfferChangedEvent change && change.Uid == lot.Uid)
                changed = change;

            return message is AuctionBoughtEvent or ExchangeErrorEvent or ExchangeLeaveEvent or TextInformationEvent { Type: TextInformationType.Error };
        });

        await context.SendAsync(new AuctionBuyRequest { Uid = lot.Uid, Price = lot.Price, Quantity = lot.Size }, cancellationToken).ConfigureAwait(false);

        return await answered.WaitAsync(context.Delays.Answer, cancellationToken).ConfigureAwait(false) switch
        {
            AuctionBoughtEvent { IsBought: true } => (AuctionPurchaseOutcome.Bought, changed?.Prices),
            null or ExchangeLeaveEvent => (AuctionPurchaseOutcome.NoAnswer, null),
            _ => (AuctionPurchaseOutcome.Refused, null),
        };
    }

    /// <summary>Asks what an item sells at, the house open to sell.</summary>
    /// <param name="context">The behavior's context.</param>
    /// <param name="itemId">The item.</param>
    /// <param name="cancellationToken">The behavior's token.</param>
    /// <returns>Its average price and its lowest ones, or <see langword="null"/> when the server did not answer or the house is closed.</returns>
    public static async Task<AuctionPricesEvent?> AskAuctionPricesAsync(this BotContext context, int itemId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (context.State.Auction is not { IsSelling: true })
            return null;

        var answered = context.Expect((side, message, _) => side is RelayDirection.FromServer && message is AuctionPricesEvent prices && prices.ItemId == itemId);

        await context.SendAsync(new AuctionPricesRequest { ItemId = itemId }, cancellationToken).ConfigureAwait(false);

        return await answered.WaitAsync(context.Delays.Answer, cancellationToken).ConfigureAwait(false) as AuctionPricesEvent;
    }

    /// <summary>Asks a house open to sell for the bank's and the haven bag's stacks beside the bags', as the client's buttons do (D698).</summary>
    /// <param name="context">The behavior's context.</param>
    /// <param name="sources">The places asked for, the bags aside, always shown.</param>
    /// <param name="cancellationToken">The behavior's token.</param>
    /// <returns>Whether the server answered: <see cref="CharacterState.Sourced"/> then holds the stacks, none when those places are empty.</returns>
    public static async Task<bool> ShowSourcesAsync(this BotContext context, IReadOnlyCollection<InventorySource> sources, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (context.State.Auction is not { IsSelling: true })
            return false;

        var answered = context.Expect((side, message, _) => side is RelayDirection.FromServer && message is InventoryContentEvent);

        await context.SendAsync(new InventorySourcesRequest { Sources = { sources }, Use = InventoryUse.Auction }, cancellationToken).ConfigureAwait(false);

        if (await answered.WaitAsync(context.Delays.Answer, cancellationToken).ConfigureAwait(false) is null)
            return false;

        await Task.Delay(context.Delays.Display, context.Time, cancellationToken).ConfigureAwait(false);

        return context.State.Auction is { IsSelling: true };
    }

    /// <summary>Puts a lot of a stack on sale, the house open to sell: one of the bags, or of another place the house shows (D698).</summary>
    /// <param name="context">The behavior's context.</param>
    /// <param name="uid">The stack.</param>
    /// <param name="lotSize">The lot's size, one of the house's.</param>
    /// <param name="price">The price of the whole lot.</param>
    /// <param name="cancellationToken">The behavior's token.</param>
    /// <returns>How it ended.</returns>
    public static async Task<AuctionSaleOutcome> SellLotAsync(this BotContext context, int uid, int lotSize, long price, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(lotSize);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(price);

        var state = context.State;

        var stack = state.Sourced.GetValueOrDefault(uid)?.Stack ?? state.Inventory.GetValueOrDefault(uid);

        if (state.Auction is not { IsSelling: true } || stack is null || stack.IsWorn || stack.Quantity < lotSize)
            return AuctionSaleOutcome.Closed;

        var answered = context.Expect((side, message, _) => side is RelayDirection.FromServer && message is AuctionLotAddedEvent or TextInformationEvent { Type: TextInformationType.Error });
        var weight = context.Expect((side, message, _) => side is RelayDirection.FromServer && message is InventoryWeightEvent);

        await context.SendAsync(new AuctionSellRequest { Uid = uid, Quantity = lotSize, Price = price }, cancellationToken).ConfigureAwait(false);

        switch (await answered.WaitAsync(context.Delays.Answer, cancellationToken).ConfigureAwait(false))
        {
            case AuctionLotAddedEvent:
                // The weight comes last, in the same millisecond: the stack is as the server left it once it came.
                await weight.WaitAsync(context.Delays.BankFollow, cancellationToken).ConfigureAwait(false);

                return AuctionSaleOutcome.OnSale;
            case TextInformationEvent { TextId: FullTextId }:
                return AuctionSaleOutcome.HouseFull;
            default:
                return AuctionSaleOutcome.Refused;
        }
    }

    private static MapElement? Find(CharacterState state, AuctionHouseKind kind)
    {
        return state.Elements.Values.FirstOrDefault(element => element.InteractiveId == InteractiveOf(kind) && element.TryGetEnabled(SkillId, out _));
    }

    private static async Task<BankOutcome> TurnToSellAsync(BotContext context, CancellationToken cancellationToken)
    {
        if (context.State is not { MapId: { } mapId, Auction: { } house })
            return BankOutcome.Refused;

        var turned = context.Expect((side, message, _) => side is RelayDirection.FromServer && message is AuctionSaleOpenedEvent or NpcActionErrorEvent);

        context.Actor.WithholdsLeaving = true;

        try
        {
            await context.SendAsync(new NpcActionRequest { Action = SellAction, MapId = mapId, NpcActorId = house.NpcActorId }, cancellationToken).ConfigureAwait(false);

            switch (await turned.WaitAsync(context.Delays.Answer, cancellationToken).ConfigureAwait(false))
            {
                case null:
                    return BankOutcome.NoAnswer;
                case NpcActionErrorEvent:
                    return BankOutcome.Refused;
            }

            await Task.Delay(context.Delays.Display, context.Time, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            context.Actor.WithholdsLeaving = false;
        }

        return context.State.Auction is { IsSelling: true } ? BankOutcome.Done : BankOutcome.Refused;
    }
}
