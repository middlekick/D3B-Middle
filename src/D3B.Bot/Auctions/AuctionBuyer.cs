using System.Collections.Frozen;
using D3B.Bot.Activities;
using D3B.Bot.Banks;
using D3B.Bot.Characters;
using D3B.Bot.Localization;
using D3B.Bot.Runtime;
using D3B.Bot.Settings;
using D3B.Data;
using D3B.Data.Items;

namespace D3B.Bot.Auctions;

/// <summary>Buys items in the auction houses for an activity, at the lowest prices, within what its profile lets it spend (D702).</summary>
/// <remarks>
/// It lives as long as the activity, which a step that repeats makes anew at each pass: the budget counts what the whole run spent,
/// from its start to its end, whatever fails and starts again in between (D731). An
/// item it could not buy is left alone from then on, with the reason, so that nothing goes to a house twice for nothing.
/// </remarks>
public sealed class AuctionBuyer
{
    // As the sale's: a house closed under the purchases is opened again, three openings in all.
    private const int ClosingsTried = 3;

    // A price that changed since the row was read is read again; a second refusal is the item's.
    private const int RefusalsTried = 2;

    private readonly PurchaseSettings _settings;
    private readonly ItemCatalog _items;
    private readonly FrozenDictionary<AuctionHouseKind, FrozenSet<long>> _maps;
    private readonly RecoveryLadder _openings = new();
    private readonly SortedDictionary<int, (int Quantity, long Kamas)> _bought = [];
    private readonly SortedDictionary<int, UnboughtReason> _unbought = [];
    private int _closings;

    /// <summary>Gets what was spent, the lots of a request never answered included.</summary>
    public long Spent { get; private set; }

    /// <summary>Gets whether the profile lets nothing be bought: a visit then only says what it would buy.</summary>
    public bool IsDry => !_settings.AllowPurchases;

    /// <summary>Gets what was bought, for the activity's report.</summary>
    public IEnumerable<ActivityCount> Counts => _bought.Select(bought => new ActivityCount(
        GameText.Of(SellTexts.Text(IsDry ? "BuyCountDry" : "BuyCount"), GameTextValue.Item(bought.Key), GameTextValue.Number(bought.Value.Quantity), GameTextValue.Number(bought.Value.Kamas)),
        bought.Key));

    /// <summary>Gets what could not be bought and why, for the activity's report.</summary>
    public IEnumerable<GameText> Warnings => _unbought.Select(left => GameText.Of(SellTexts.Text($"Unbought{left.Value}"), GameTextValue.Item(left.Key)));

    /// <summary>Initializes a new instance of the <see cref="AuctionBuyer"/> class.</summary>
    /// <param name="settings">What the profile lets be spent.</param>
    /// <param name="tables">The pack's tables: its items, and the hints that place the houses.</param>
    public AuctionBuyer(PurchaseSettings settings, GameTables tables)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(tables);

        _settings = settings;
        _items = tables.Items;
        _maps = AuctionHouses.MapsOf(tables);
    }

    /// <summary>Tells how many of an item were bought.</summary>
    /// <param name="itemId">The item.</param>
    /// <returns>How many, those a dry visit would have bought included.</returns>
    public int BoughtOf(int itemId)
    {
        return _bought.GetValueOrDefault(itemId).Quantity;
    }

    /// <summary>Tells why an item is bought no more.</summary>
    /// <param name="itemId">The item.</param>
    /// <returns>The reason, or <see langword="null"/> while it may be.</returns>
    public UnboughtReason? ReasonOf(int itemId)
    {
        return _unbought.TryGetValue(itemId, out var reason) ? reason : null;
    }

    /// <summary>Tells whether an item may still be bought: a house sells it, and nothing kept it from being bought so far.</summary>
    /// <param name="itemId">The item.</param>
    /// <returns>Whether it may.</returns>
    public bool MayBuy(int itemId)
    {
        return !_unbought.ContainsKey(itemId) && HouseOf(itemId) is not null;
    }

    /// <summary>Goes to the auction house of the first item that may be bought, and buys there all of those given that it sells.</summary>
    /// <param name="context">The step's context, the character free.</param>
    /// <param name="wanted">The items and how many of each are still wanted.</param>
    /// <param name="useZaaps">Whether the journey may take a zaap.</param>
    /// <param name="cancellationToken">The step's token.</param>
    /// <returns>Whether a house was tried: <see langword="false"/> once none of the items may be bought.</returns>
    public async Task<bool> VisitAsync(BotContext context, IReadOnlyCollection<ItemAmount> wanted, bool useZaaps, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(wanted);

        foreach (var item in wanted.Where(item => HouseOf(item.ItemId) is null))
            Leave(context, item, UnboughtReason.NotTaken);

        var left = wanted.Where(item => item.Amount > 0 && MayBuy(item.ItemId)).ToList();

        if (left.Count is 0)
            return false;

        var kind = HouseOf(left[0].ItemId)!.Value;

        left.RemoveAll(item => HouseOf(item.ItemId) != kind);

        var outcome = await _openings.TryAsync(
            context,
            "the auction house",
            token => context.OpenAuctionAsync(kind, _maps[kind], useZaaps, token),
            opened => opened is BankOutcome.Done or BankOutcome.NoBank,
            cancellationToken).ConfigureAwait(false);

        if (outcome is not BankOutcome.Done)
        {
            foreach (var item in left)
                Leave(context, item, UnboughtReason.NoHouse);

            return true;
        }

        var opened = 0;
        var isOpen = true;

        foreach (var item in left)
        {
            isOpen = await BuyAsync(context, item, opened, cancellationToken).ConfigureAwait(false);

            if (!isOpen)
                break;

            opened = item.ItemId;
        }

        // The client shows the last purchase before the leaving closes the house (D132).
        await Task.Delay(context.Delays.Display, context.Time, cancellationToken).ConfigureAwait(false);
        await context.LeaveBankAsync(cancellationToken).ConfigureAwait(false);

        if (isOpen)
            _closings = 0;
        else if (++_closings >= ClosingsTried)
            left.ForEach(item => Leave(context, item, UnboughtReason.NoHouse));

        return true;
    }

    private AuctionHouseKind? HouseOf(int itemId)
    {
        return _items.TryGetItem(itemId, out var item) && _items.TryGetType(item.TypeId, out var type) ? AuctionHouses.HouseOf(type) : null;
    }

    // Tells whether the house is still open.
    private async Task<bool> BuyAsync(BotContext context, ItemAmount item, int openedId, CancellationToken cancellationToken)
    {
        if (context.State.Auction is not { } house)
            return false;

        if (_settings.LimitOf(item.ItemId, context.State.AveragePrices.GetValueOrDefault(item.ItemId)) is not { } limit)
        {
            Leave(context, item, UnboughtReason.NoLimit);

            return true;
        }

        if (await ReadAsync(context, item.ItemId, openedId, house, cancellationToken).ConfigureAwait(false) is not { } lots)
            return Refuse(context, item);

        var refusals = 0;

        for (var left = item.Amount; left > 0;)
        {
            var room = RoomFor(context.State, item.ItemId);

            if (AuctionLot.Choose(lots, left, limit, LeftOf(context), IsDry ? long.MaxValue : context.State.Kamas, room, out var reason) is not { } lot)
            {
                Leave(context, item with { Amount = left }, reason);

                return true;
            }

            if (!IsDry)
            {
                var (outcome, prices) = await context.BuyLotAsync(lot, cancellationToken).ConfigureAwait(false);

                // Never answered, it may have been bought: the budget counts it.
                if (outcome is AuctionPurchaseOutcome.NoAnswer)
                    Spend(context, lot.Price);

                if (outcome is not AuctionPurchaseOutcome.Bought)
                {
                    if (outcome is AuctionPurchaseOutcome.NoAnswer || ++refusals >= RefusalsTried)
                        return Refuse(context, item with { Amount = left });

                    prices = null;
                }

                await Task.Delay(context.Delays.Display, context.Time, cancellationToken).ConfigureAwait(false);

                if (prices is not null)
                    lots = [.. lots.Where(other => other.Uid != lot.Uid), .. LotsOf(lot.Uid, prices, house)];
                else if (await ReadAsync(context, item.ItemId, item.ItemId, house, cancellationToken).ConfigureAwait(false) is { } read)
                    lots = read;
                else
                    return Refuse(context, item with { Amount = left });

                if (outcome is not AuctionPurchaseOutcome.Bought)
                    continue;
            }

            Spend(context, lot.Price);
            left -= lot.Size;

            var (quantity, kamas) = _bought.GetValueOrDefault(item.ItemId);

            _bought[item.ItemId] = (quantity + lot.Size, kamas + lot.Price);

            var rest = LeftOf(context);

            if (IsDry)
                BuyLog.Would(context.Log, context.State.Key.CharacterId, lot.Size, item.ItemId, lot.Price);
            else
                BuyLog.Bought(context.Log, context.State.Key.CharacterId, lot.Size, item.ItemId, lot.Price, rest);
        }

        return true;
    }

    // What a dry visit would spend is its own; what is spent for good counts against every step of the run.
    private long LeftOf(BotContext context)
    {
        return _settings.Budget - Math.Max(Spent, context.Spent);
    }

    private void Spend(BotContext context, long kamas)
    {
        Spent += kamas;

        if (!IsDry)
            context.Spend(kamas);
    }

    // A house closed meanwhile is no refusal of the item's.
    private bool Refuse(BotContext context, ItemAmount item)
    {
        if (context.State.Auction is null)
            return false;

        Leave(context, item, UnboughtReason.Refused);

        return true;
    }

    private static async Task<List<AuctionLot>?> ReadAsync(BotContext context, int itemId, int openedId, OpenAuctionHouse house, CancellationToken cancellationToken)
    {
        var offers = await context.OpenAuctionRowAsync(itemId, openedId, cancellationToken).ConfigureAwait(false);

        // The client shows the row before a lot of it is bought.
        await Task.Delay(context.Delays.Display, context.Time, cancellationToken).ConfigureAwait(false);

        return offers is null ? null : [.. offers.Offers.SelectMany(offer => LotsOf(offer.Uid, offer.Prices, house))];
    }

    private static IEnumerable<AuctionLot> LotsOf(int uid, IEnumerable<long> prices, OpenAuctionHouse house)
    {
        return house.LotSizes.Zip(prices, (size, price) => new AuctionLot(uid, size, price));
    }

    private long RoomFor(CharacterState state, int itemId)
    {
        return state.MaxWeight > 0 && _items.TryGetItem(itemId, out var item) && item.Weight > 0 ? Math.Max(0, state.MaxWeight - state.Weight) / item.Weight : long.MaxValue;
    }

    private void Leave(BotContext context, ItemAmount item, UnboughtReason reason)
    {
        if (_unbought.TryAdd(item.ItemId, reason))
            BuyLog.Unbought(context.Log, context.State.Key.CharacterId, item.Amount, item.ItemId, reason);
    }
}
