using D3B.Bot.Banks;
using D3B.Bot.Characters;
using D3B.Bot.Interactives;
using D3B.Bot.Runtime;
using D3B.Network.Relay;
using D3B.Protocol.Game;

namespace D3B.Bot.Auctions;

/// <summary>The auction house: going to the nearest one, opening it to sell, asking an item's prices and putting lots on sale (D642).</summary>
/// <remarks>
/// <para>
/// Measured on the owner's own visits of 2026-12-28, client 3.8.4.9: a house is an element of the maps the client's world map
/// marks with its hint, interactive 313 for the resources and 315 for the consumables, used with skill 355. It opens to buy; the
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

    /// <summary>The most lots a character has on sale in one house, which text 67 said on 2026-12-28 (D642).</summary>
    public const int MostLots = 200;

    /// <summary>Gets the picture the client's world map marks a house with.</summary>
    /// <param name="kind">The house.</param>
    /// <returns>The hint's graphic.</returns>
    public static int HintOf(AuctionHouseKind kind)
    {
        return kind is AuctionHouseKind.Resources ? 226 : 228;
    }

    /// <summary>Gets the interactive the server names a house's element with.</summary>
    /// <param name="kind">The house.</param>
    /// <returns>The interactive's id.</returns>
    public static int InteractiveOf(AuctionHouseKind kind)
    {
        return kind is AuctionHouseKind.Resources ? 313 : 315;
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

        // The client shows the house before it turns.
        await Task.Delay(context.Delays.Display, context.Time, cancellationToken).ConfigureAwait(false);

        return await TurnToSellAsync(context, cancellationToken).ConfigureAwait(false);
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

    /// <summary>Puts a lot of a stack of the inventory on sale, the house open to sell.</summary>
    /// <param name="context">The behavior's context.</param>
    /// <param name="uid">The inventory's stack.</param>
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

        if (state.Auction is not { IsSelling: true } || !state.Inventory.TryGetValue(uid, out var stack) || stack.IsWorn || stack.Quantity < lotSize)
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
