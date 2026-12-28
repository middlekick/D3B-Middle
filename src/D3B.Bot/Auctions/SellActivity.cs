using System.Collections.Frozen;
using System.Collections.Immutable;
using D3B.Bot.Activities;
using D3B.Bot.Banks;
using D3B.Bot.Characters;
using D3B.Bot.Localization;
using D3B.Bot.Runtime;
using D3B.Bot.Transfers;
using D3B.Data;
using D3B.Data.Items;
using D3B.Protocol.Game;

namespace D3B.Bot.Auctions;

/// <summary>Sells what the bags hold in the auction houses, each lot at the lowest price shown for its size, then says what it sold (D642).</summary>
/// <remarks>
/// <para>
/// It goes to the resources' house, then the consumables', each only when the bags hold something for it. There it asks each item's
/// prices once, and cuts its stacks in the largest lots first: 1,234 objects make one lot of 1,000, two of 100, three of 10 and four
/// of 1. A size nobody sells has no price to follow, so the next smaller one takes its objects.
/// </para>
/// <para>
/// The lowest price may be a mistake or a trap: under the share of the average price the settings give, the size is left out, and
/// over <see cref="MostTimesAverage"/> times it too, since the house takes its tax on the asked price at once. What stays unsold is
/// said with its reason.
/// </para>
/// </remarks>
public sealed class SellActivity : BotActivity
{
    /// <summary>The most a lot is sold at, in times what its objects are worth at the game's average price: 3.4 was the highest of the 336 lowest prices measured.</summary>
    public const int MostTimesAverage = 10;

    // As the transfer's storage (D563): a house closed under the sale is opened again, three openings in all.
    private const int ClosingsTried = 3;

    private readonly SellSettings _settings;
    private readonly ItemCatalog _items;
    private readonly TransferFilter _filter;
    private readonly FrozenDictionary<AuctionHouseKind, FrozenSet<long>> _maps;
    private readonly RecoveryLadder _openings = new();
    private readonly BusyWait _busy = new();
    private readonly Queue<AuctionHouseKind> _left = new(Enum.GetValues<AuctionHouseKind>());
    private readonly SortedDictionary<int, (int Lots, long Kamas)> _sold = [];
    private readonly SortedDictionary<int, UnsoldReason> _unsold = [];
    private int _closings;
    private volatile ActivityReport? _report;

    /// <inheritdoc/>
    public override ActivityReport? Report => _report;

    /// <inheritdoc/>
    public override bool UsesTeleports => _settings.UseZaaps;

    /// <summary>Initializes a new instance of the <see cref="SellActivity"/> class.</summary>
    /// <param name="settings">What to sell, and at which prices.</param>
    /// <param name="tables">The pack's tables: its items, and the hints that place the houses.</param>
    public SellActivity(SellSettings settings, GameTables tables)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(tables);

        _settings = settings;
        _items = tables.Items;
        _filter = new TransferFilter(
            new TransferSettings
            {
                Categories = [.. settings.Houses.Select(CategoryOf)],
                Types = settings.Types,
                Items = settings.Items,
                ExcludedTypes = settings.ExcludedTypes,
                ExcludedItems = settings.ExcludedItems,
            },
            tables.Items);

        var hints = tables.Hints.Hints.ToArray();

        _maps = Enum.GetValues<AuctionHouseKind>()
            .ToFrozenDictionary(kind => kind, kind => hints.Where(hint => hint.Gfx == AuctionHouses.HintOf(kind)).Select(hint => hint.MapId).ToFrozenSet());
    }

    private static ItemCategory CategoryOf(AuctionHouseKind kind)
    {
        return kind is AuctionHouseKind.Resources ? ItemCategory.Resource : ItemCategory.Consumable;
    }

    private static ActivityException Failure(string message, string key)
    {
        return new ActivityException(message, GameText.Of(SellTexts.Text(key))) { IsFinal = true };
    }

    /// <inheritdoc/>
    public override InterruptionResponse OnInterrupted(Interruption reason)
    {
        _busy.Reset();

        return base.OnInterrupted(reason);
    }

    /// <inheritdoc/>
    public override async Task<bool> StepAsync(BotContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (await _busy.WaitAsync(context, Failure, cancellationToken).ConfigureAwait(false))
            return true;

        while (_left.TryPeek(out var next) && ItemsFor(context.State, next).Count is 0)
            _left.Dequeue();

        if (!_left.TryPeek(out var kind))
        {
            End(context);

            return false;
        }

        Publish($"Doing{kind}");
        await OpenAsync(context, kind, cancellationToken).ConfigureAwait(false);

        var over = await SellAllAsync(context, kind, cancellationToken).ConfigureAwait(false);

        // The client shows the last sale before the leaving closes the house (D132).
        await Task.Delay(context.Delays.Display, context.Time, cancellationToken).ConfigureAwait(false);
        await context.LeaveBankAsync(cancellationToken).ConfigureAwait(false);

        // What was sold left the bags: a house opened again goes on with the rest.
        if (!over && ++_closings < ClosingsTried)
            return true;

        if (!over)
            throw Failure("The auction house closed under the sale, three times.", "FailClosed");

        _closings = 0;
        _left.Dequeue();

        return true;
    }

    private async Task OpenAsync(BotContext context, AuctionHouseKind kind, CancellationToken cancellationToken)
    {
        var outcome = await _openings.TryAsync(
            context,
            "the auction house",
            token => context.OpenAuctionSaleAsync(kind, _maps[kind], _settings.UseZaaps, token),
            opened => opened is BankOutcome.Done or BankOutcome.NoBank,
            cancellationToken).ConfigureAwait(false);

        if (outcome is BankOutcome.NoBank)
            throw Failure("No auction house can be reached.", "FailNoHouse");

        if (outcome is not BankOutcome.Done)
            throw Failure($"The auction house could not be opened to sell, even after the recovery ladder: {outcome}.", "FailNotOpened");
    }

    // Tells whether the house was gone through, rather than closed under the sale.
    private async Task<bool> SellAllAsync(BotContext context, AuctionHouseKind kind, CancellationToken cancellationToken)
    {
        var items = ItemsFor(context.State, kind);

        for (var index = 0; index < items.Count; index++)
        {
            var itemId = items[index];

            if (context.State.Auction is not { IsSelling: true } house)
                return false;

            if (!_items.TryGetItem(itemId, out var item) || !house.ItemTypes.Contains(item.TypeId) || item.Level > house.MaxLevel)
            {
                LeaveUnsold(context, itemId, UnsoldReason.NotTaken);
                continue;
            }

            if (LargestLot(context.State, itemId) < (int)_settings.SmallestLot)
                continue;

            if (await context.AskAuctionPricesAsync(itemId, cancellationToken).ConfigureAwait(false) is not { } prices)
            {
                if (context.State.Auction is not { IsSelling: true })
                    return false;

                LeaveUnsold(context, itemId, UnsoldReason.Refused);
                continue;
            }

            await Task.Delay(context.Delays.Display, context.Time, cancellationToken).ConfigureAwait(false);

            switch (await SellItemAsync(context, itemId, prices, house.LotSizes, cancellationToken).ConfigureAwait(false))
            {
                case AuctionSaleOutcome.Closed:
                    return false;
                case AuctionSaleOutcome.HouseFull:
                    foreach (var left in items.Skip(index))
                        LeaveUnsold(context, left, UnsoldReason.HouseFull);

                    return true;
                case AuctionSaleOutcome.Refused:
                    LeaveUnsold(context, itemId, UnsoldReason.Refused);
                    break;
            }

            Publish($"Doing{kind}");
        }

        return true;
    }

    private async Task<AuctionSaleOutcome> SellItemAsync(BotContext context, int itemId, AuctionPricesEvent prices, ImmutableArray<int> lotSizes, CancellationToken cancellationToken)
    {
        var stacks = Stacks(context.State, itemId);
        var available = stacks.Sum(stack => stack.Quantity) - _settings.Keep;
        var largest = LargestLot(context.State, itemId);
        var sizes = Priced(prices, lotSizes).Where(lot => lot.Size >= (int)_settings.SmallestLot && lot.Size <= largest).ToList();
        var accepted = sizes.Where(lot => IsFair(lot.Price, lot.Size * prices.AveragePrice)).OrderByDescending(lot => lot.Size).ToList();

        if (accepted.Count is 0)
        {
            LeaveUnsold(context, itemId, sizes.Count is 0 ? UnsoldReason.NoPrice : UnsoldReason.AbnormalPrice);

            return AuctionSaleOutcome.OnSale;
        }

        foreach (var stack in stacks)
        {
            var quantity = Math.Min(stack.Quantity, available);

            foreach (var (size, price) in accepted)
            {
                for (; quantity >= size; quantity -= size, available -= size)
                {
                    var outcome = await SellAsync(context, stack, size, price, cancellationToken).ConfigureAwait(false);

                    if (outcome is not AuctionSaleOutcome.OnSale)
                        return outcome;
                }
            }
        }

        return AuctionSaleOutcome.OnSale;
    }

    private async Task<AuctionSaleOutcome> SellAsync(BotContext context, InventoryItem stack, int size, long price, CancellationToken cancellationToken)
    {
        var character = context.State.Key.CharacterId;

        if (_settings.DryRun)
        {
            SellLog.Would(context.Log, character, size, stack.ItemId, price);
        }
        else
        {
            var outcome = await context.SellLotAsync(stack.Uid, size, price, cancellationToken).ConfigureAwait(false);

            if (outcome is not AuctionSaleOutcome.OnSale)
                return outcome;

            SellLog.OnSale(context.Log, character, size, stack.ItemId, price);
            await Task.Delay(context.Delays.Display, context.Time, cancellationToken).ConfigureAwait(false);
        }

        var (lots, kamas) = _sold.GetValueOrDefault(stack.ItemId);

        _sold[stack.ItemId] = (lots + 1, kamas + price);

        return AuctionSaleOutcome.OnSale;
    }

    private static IEnumerable<(int Size, long Price)> Priced(AuctionPricesEvent prices, ImmutableArray<int> lotSizes)
    {
        return lotSizes.Zip(prices.Lowest?.Prices ?? []).Where(lot => lot.Second > 0);
    }

    private bool IsFair(long price, long worth)
    {
        // An item the game has no average price of cannot be judged: only a profile without a least price sells it.
        return worth <= 0 ? _settings.LeastPrice is 0 : price * 100 >= worth * _settings.LeastPrice && price <= worth * MostTimesAverage;
    }

    private List<int> ItemsFor(CharacterState state, AuctionHouseKind kind)
    {
        return [.. state.Inventory.Values
            .Where(stack => !stack.IsWorn && !_unsold.ContainsKey(stack.ItemId) && _filter.Moves(stack.ItemId) && IsFor(stack.ItemId, kind))
            .Select(stack => stack.ItemId)
            .Distinct()
            .Order()];
    }

    private bool IsFor(int itemId, AuctionHouseKind kind)
    {
        return _items.TryGetItem(itemId, out var item) && _items.TryGetType(item.TypeId, out var type) && type.CategoryId == (int)CategoryOf(kind);
    }

    private static List<InventoryItem> Stacks(CharacterState state, int itemId)
    {
        return [.. state.Inventory.Values.Where(stack => stack.ItemId == itemId && !stack.IsWorn).OrderByDescending(stack => stack.Quantity)];
    }

    // A lot comes out of one stack, and what is kept out of them all.
    private int LargestLot(CharacterState state, int itemId)
    {
        var stacks = Stacks(state, itemId);

        return stacks.Count is 0 ? 0 : Math.Min(stacks[0].Quantity, stacks.Sum(stack => stack.Quantity) - _settings.Keep);
    }

    private void LeaveUnsold(BotContext context, int itemId, UnsoldReason reason)
    {
        _unsold[itemId] = reason;
        SellLog.Unsold(context.Log, context.State.Key.CharacterId, itemId, reason);
    }

    private void End(BotContext context)
    {
        var lots = _sold.Values.Sum(sold => sold.Lots);
        var kamas = _sold.Values.Sum(sold => sold.Kamas);

        SellLog.Over(context.Log, context.State.Key.CharacterId, lots, _sold.Count, kamas, _unsold.Count);
        Publish(_settings.DryRun ? "DoingDryRun" : "DoingOver");
    }

    private void Publish(string doing)
    {
        _report = new ActivityReport
        {
            Doing = GameText.Of(SellTexts.Text(doing), GameTextValue.Number(_sold.Values.Sum(sold => sold.Lots)), GameTextValue.Number(_sold.Values.Sum(sold => sold.Kamas))),
            Counts = [.. _sold.Select(sold => new ActivityCount(GameText.Of(SellTexts.Text("CountItem"), GameTextValue.Item(sold.Key), GameTextValue.Number(sold.Value.Lots), GameTextValue.Number(sold.Value.Kamas)), sold.Key))],
            Warnings = [.. _unsold.Select(left => GameText.Of(SellTexts.Text($"Warning{left.Value}"), GameTextValue.Item(left.Key)))],
        };
    }
}
