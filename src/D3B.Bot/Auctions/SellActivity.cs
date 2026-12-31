using System.Collections.Frozen;
using System.Collections.Immutable;
using D3B.Bot.Activities;
using D3B.Bot.Banks;
using D3B.Bot.Characters;
using D3B.Bot.Localization;
using D3B.Bot.Runtime;
using D3B.Bot.Smithmagic;
using D3B.Bot.Stocks;
using D3B.Bot.Transfers;
using D3B.Data;
using D3B.Data.Items;
using D3B.Protocol.Game;

namespace D3B.Bot.Auctions;

/// <summary>Sells what the bags, the bank and the haven bag hold in the auction houses, each lot at the lowest price shown for its size, then says what it sold (D642).</summary>
/// <remarks>
/// <para>
/// It goes to the resources' house, then the consumables', each only when the bags hold something for it. There it asks each item's
/// prices once, and cuts its stacks in the largest lots first: 1,234 objects make one lot of 1,000, two of 100, three of 10 and four
/// of 1. A size nobody sells has no price to follow, so the next smaller one takes its objects.
/// </para>
/// <para>
/// The lowest price may be a mistake or a trap: under the share of the average price the settings give, the size is left out, and
/// over <see cref="MostTimesAverage"/> times it too, since the house takes its tax on the asked price at once. Such a lot is left for
/// the owner to agree to (D757). What stays unsold is said with its reason.
/// </para>
/// <para>
/// The bank's and the haven bag's objects are sold from the house itself, which lists them when asked (D698). A house that does not
/// answer leaves the bank to the older way: its dearest lots taken out by the pods left, sold, and so on (D651).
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
    private readonly Lazy<RuneBook> _runes;
    private readonly RecoveryLadder _openings = new();
    private readonly BusyWait _busy = new();
    private readonly Queue<AuctionHouseKind> _left = new();
    private readonly SortedDictionary<int, (int Lots, long Kamas)> _sold = [];
    private readonly SortedDictionary<int, UnsoldReason> _unsold = [];
    private readonly SortedDictionary<AuctionHouseKind, int> _full = [];
    private readonly RecoveryLadder _bankOpenings = new();
    private readonly BankingPreferences _banking;

    // What the bags held of each item before the first of it came out of the bank: what is above goes back (D651).
    private readonly Dictionary<int, int> _own = [];

    // Each item taken out of the bank, with the lots of it sold by then: taken out in part, it is taken again only once more were
    // sold, so that a bank no price sells is not gone through for ever; taken whole, never again.
    private readonly Dictionary<int, int> _drawn = [];

    // The houses the profile may sell in, and the places beside the bags it sells from (D698).
    private readonly FrozenSet<AuctionHouseKind> _wanted;
    private readonly ImmutableArray<InventorySource> _sources;

    // What the last house showed as it was left, to know which houses are worth the way; not known before the first is open.
    private List<InventoryItem>? _shown;
    private bool _showsSources;
    private bool _asksSources;

    // What a dry run found in the bank, which it takes nothing out of.
    private List<InventoryItem> _wouldTake = [];

    // The value of the dearest lot left in the bank: the bags' cheaper ones wait for it.
    private long _floor;
    private bool _bankOver;

    // Whether the last visit took out all there was to sell: the bank is gone back to only to put something back.
    private bool _emptied;
    private bool _noRoom;

    // How many of an item the owner's rules let go (D750).
    private Func<int, long> _spare = _ => long.MaxValue;
    private int _closings;
    private volatile ActivityReport? _report;

    /// <inheritdoc/>
    public override ActivityReport? Report => _report;

    /// <inheritdoc/>
    public override bool UsesTeleports => _settings.UseZaaps;

    /// <inheritdoc/>
    public override bool BanksByTeleport => _banking.UseZaapsOf(false, _settings.UseZaaps);

    /// <summary>Initializes a new instance of the <see cref="SellActivity"/> class.</summary>
    /// <param name="settings">What to sell, and at which prices.</param>
    /// <param name="tables">The pack's tables: its items, and the hints that place the houses.</param>
    /// <param name="banking">The host's banking, whose journeys follow the profile's zaaps unless it says otherwise.</param>
    public SellActivity(SellSettings settings, GameTables tables, BankingPreferences? banking = null)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(tables);

        _settings = settings;
        _banking = banking ?? new BankingPreferences();
        _items = tables.Items;

        // The bank is gone to only once a house did not show it.
        _bankOver = true;
        _sources = [.. settings.FromBank ? [InventorySource.Bank] : Array.Empty<InventorySource>(), .. settings.FromHavenBag ? [InventorySource.HavenBag] : Array.Empty<InventorySource>()];
        _asksSources = _sources.Length > 0;
        _wanted = [.. settings.Houses, .. settings.Types.Concat(settings.Items.Select(id => _items.TryGetItem(id, out var item) ? item.TypeId : 0)).Select(HouseOf).OfType<AuctionHouseKind>()];
        SeekHouses();

        _filter = new TransferFilter(
            new TransferSettings
            {
                Types = [.. settings.Types, .. tables.Items.Types.ToArray().Where(type => AuctionHouses.HouseOf(type) is { } house && settings.Houses.Contains(house)).Select(type => type.Id)],
                Items = settings.Items,
                ExcludedTypes = settings.ExcludedTypes,
                ExcludedItems = settings.ExcludedItems,
            },
            tables.Items);

        _maps = AuctionHouses.MapsOf(tables);
        _runes = new Lazy<RuneBook>(() => new RuneBook(tables));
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

        _spare = item => context.SpareOf(item, StockUse.Sale);

        while (_left.TryPeek(out var next) && ItemsFor(context.State, next).Count is 0 && !IsUnknown(next))
            _left.Dequeue();

        if (!_left.TryPeek(out var kind))
        {
            if (!_bankOver && !(_emptied && !HoldsUnsold(context.State)))
            {
                await VisitBankAsync(context, cancellationToken).ConfigureAwait(false);

                return true;
            }

            End(context);

            return false;
        }

        Publish($"Doing{kind}");
        await OpenAsync(context, kind, cancellationToken).ConfigureAwait(false);

        if (_asksSources && !await ShowSourcesAsync(context, cancellationToken).ConfigureAwait(false))
            return true;

        var over = await SellAllAsync(context, kind, cancellationToken).ConfigureAwait(false);

        // The client shows the last sale before the leaving closes the house (D132).
        await Task.Delay(context.Delays.Display, context.Time, cancellationToken).ConfigureAwait(false);

        // A house closed by itself took what it showed with it: the next one says it again.
        _shown = _asksSources && context.State.Auction is not null ? Shown(context.State) : null;
        _showsSources = false;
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

    // Asks the house for the other places' stacks. One that does not answer is left for the bank's own way, as before D698.
    private async Task<bool> ShowSourcesAsync(BotContext context, CancellationToken cancellationToken)
    {
        _showsSources = await context.ShowSourcesAsync(_sources, cancellationToken).ConfigureAwait(false);

        // Closed meanwhile, it is opened again.
        if (_showsSources || context.State.Auction is not { IsSelling: true })
            return _showsSources || ++_closings < ClosingsTried ? _showsSources : throw Failure("The auction house closed under the sale, three times.", "FailClosed");

        SellLog.NoSources(context.Log, context.State.Key.CharacterId);
        _asksSources = false;
        _bankOver = !_settings.FromBank;

        // The bank's dearest lots come before the bags' own.
        if (_settings.FromBank)
            _left.Clear();

        await context.LeaveBankAsync(cancellationToken).ConfigureAwait(false);

        return false;
    }

    // Tells whether a house may hold something to sell that only an open house says.
    private bool IsUnknown(AuctionHouseKind kind)
    {
        return _asksSources && _shown is null && _wanted.Contains(kind) && !_full.ContainsKey(kind);
    }

    private List<InventoryItem> Shown(CharacterState state)
    {
        return state.Sourced.Count > 0
            ? [.. state.Sourced.Values.Where(sourced => _settings.FromBags || sourced.Carried is 0).Select(sourced => sourced.Stack)]
            : _settings.FromBags ? [.. state.Inventory.Values.Where(stack => !stack.IsWorn)] : [];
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
                    _full[kind] = items.Count - index;
                    SellLog.Full(context.Log, context.State.Key.CharacterId, kind, items.Count - index);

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
        var available = FreeOf(itemId, stacks.Sum(stack => stack.Quantity));
        var largest = LargestLot(context.State, itemId);
        var sizes = Priced(prices, lotSizes).Where(lot => lot.Size >= (int)_settings.SmallestLot && lot.Size <= largest).ToList();
        var fair = sizes.Where(lot => IsFair(lot.Price, lot.Size * prices.AveragePrice)).ToList();

        // The largest lot alone is asked about: agreed to, it is sold at once, else the next sale does it (D757).
        if (fair.Count is 0 && sizes.Count > 0 && !_settings.DryRun)
        {
            var (size, price) = sizes.MaxBy(lot => lot.Size);

            if (context.Confirms(true, itemId, size, price, size * prices.AveragePrice))
                fair = [(size, price)];
        }

        var accepted = fair.Where(lot => lot.Price >= _settings.LeastLotValue).OrderByDescending(lot => lot.Size).ToList();

        if (accepted.Count is 0)
        {
            LeaveUnsold(context, itemId, sizes.Count is 0 ? UnsoldReason.NoPrice : fair.Count is 0 ? _settings.DryRun ? UnsoldReason.AbnormalPrice : UnsoldReason.Unusual : UnsoldReason.TooCheap);

            return AuctionSaleOutcome.OnSale;
        }

        foreach (var stack in stacks)
        {
            var quantity = Math.Min(stack.Quantity, available);

            foreach (var (size, price) in accepted)
            {
                for (; quantity >= size && LotsLeft(itemId) > 0; quantity -= size, available -= size)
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
            // A dry run puts nothing on sale, so the server never says the house is full.
            if (_sold.Where(sold => IsFor(sold.Key, _left.Peek())).Sum(sold => sold.Value.Lots) >= AuctionHouses.MostLots)
                return AuctionSaleOutcome.HouseFull;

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

    // The dearest lots first: the house takes a limited number of them (D651).
    private List<int> ItemsFor(CharacterState state, AuctionHouseKind kind)
    {
        return _full.ContainsKey(kind) ? [] : [.. Carried(state)
            .Select(stack => stack.ItemId)
            .Distinct()
            .Where(itemId => IsSellable(state, itemId) && IsFor(itemId, kind))
            .Select(itemId => (ItemId: itemId, Value: LotValue(state, itemId, LargestLot(state, itemId))))
            .Where(item => (item.Value >= _floor || _own.ContainsKey(item.ItemId)) && IsDear(state, item.ItemId, item.Value))
            .OrderByDescending(item => item.Value)
            .ThenBy(item => item.ItemId)
            .Select(item => item.ItemId)];
    }

    private bool IsSellable(CharacterState state, int itemId)
    {
        return !_unsold.ContainsKey(itemId) && LotsLeft(itemId) > 0 && _filter.Moves(itemId);
    }

    // An item the server gave no average price of is asked at the house rather than left out.
    private bool IsDear(CharacterState state, int itemId, long value)
    {
        return value >= _settings.LeastLotValue || !state.AveragePrices.ContainsKey(itemId);
    }

    private int LotsLeft(int itemId)
    {
        return _settings.MostLots is 0 ? int.MaxValue : _settings.MostLots - _sold.GetValueOrDefault(itemId).Lots;
    }

    // The largest lot a quantity makes, at the game's average price.
    private static long LotValue(CharacterState state, int itemId, int quantity)
    {
        return LotOf(quantity) * state.AveragePrices.GetValueOrDefault(itemId);
    }

    private static int LotOf(int quantity)
    {
        return Enum.GetValues<AuctionLotSize>().Select(size => (int)size).Where(size => size <= quantity).DefaultIfEmpty().Max();
    }

    private IEnumerable<InventoryItem> Carried(CharacterState state)
    {
        return Held(state).Concat(_wouldTake).Where(stack => !IsWellRolled(stack));
    }

    // A house that shows the other places is read as it changes; between two, what the last showed stands.
    private IEnumerable<InventoryItem> Held(CharacterState state)
    {
        return _showsSources ? Shown(state)
            : _shown ?? state.Inventory.Values.Where(stack => !stack.IsWorn && (_settings.FromBags || _own.ContainsKey(stack.ItemId)));
    }

    // An equipment sells at its worst roll's price: a better one is left to its owner (D693).
    private bool IsWellRolled(InventoryItem stack)
    {
        return !stack.Effects.IsEmpty && _filter.Moves(stack.ItemId) && IsFor(stack.ItemId, AuctionHouseKind.Equipment)
            && RuneBook.QualityOf(_runes.Value.LinesOf(stack)) * 100 > _settings.MostQuality;
    }

    private AuctionHouseKind? HouseOf(int typeId)
    {
        return _items.TryGetType(typeId, out var type) ? AuctionHouses.HouseOf(type) : null;
    }

    private bool IsFor(int itemId, AuctionHouseKind kind)
    {
        return _items.TryGetItem(itemId, out var item) && _items.TryGetType(item.TypeId, out var type) && AuctionHouses.HouseOf(type) == kind;
    }

    private List<InventoryItem> Stacks(CharacterState state, int itemId)
    {
        return [.. Carried(state).Where(stack => stack.ItemId == itemId).OrderByDescending(stack => stack.Quantity)];
    }

    // A lot comes out of one stack, and what is kept out of them all.
    private int LargestLot(CharacterState state, int itemId)
    {
        var stacks = Stacks(state, itemId);

        return stacks.Count is 0 ? 0 : Math.Min(stacks[0].Quantity, FreeOf(itemId, stacks.Sum(stack => stack.Quantity)));
    }

    // What the profile keeps and what the owner's rules hold back: the more of the two stays.
    private int FreeOf(int itemId, int held)
    {
        return (int)Math.Min(held - _settings.Keep, _spare(itemId));
    }

    private void SeekHouses()
    {
        foreach (var kind in Enum.GetValues<AuctionHouseKind>())
            _left.Enqueue(kind);
    }

    // Puts back what the last round could not sell, then takes out the dearest lots the pods hold (D651). The houses are
    // sought after it; nothing left to take ends the bank's part.
    private async Task VisitBankAsync(BotContext context, CancellationToken cancellationToken)
    {
        Publish("DoingBank");

        var outcome = await _bankOpenings.TryAsync(
            context,
            "the bank",
            async token => await context.GoToBankerAsync(BanksByTeleport, token).ConfigureAwait(false) is var reached and not BankOutcome.Done
                ? reached
                : await context.OpenBankAsync(token).ConfigureAwait(false),
            opened => opened is BankOutcome.Done or BankOutcome.NoBank,
            cancellationToken).ConfigureAwait(false);

        if (outcome is BankOutcome.NoBank)
            throw Failure("No bank can be reached.", "FailNoBank");

        if (outcome is not BankOutcome.Done)
            throw Failure($"The bank could not be opened, even after the recovery ladder: {outcome}.", "FailBankNotOpened");

        await Task.Delay(context.Delays.Display, context.Time, cancellationToken).ConfigureAwait(false);

        if (_settings.DryRun)
        {
            _wouldTake = [.. (context.State.Storage?.Stacks.Values ?? []).Where(stack => _filter.Moves(stack.ItemId)).Select(stack => new InventoryItem(stack.Uid, stack.ItemId, stack.Quantity, InventoryItem.NotWorn))];
            _bankOver = true;
        }
        else
        {
            await GiveBackAsync(context, cancellationToken).ConfigureAwait(false);
            await TakeOutAsync(context, cancellationToken).ConfigureAwait(false);
        }

        await Task.Delay(context.Delays.Display, context.Time, cancellationToken).ConfigureAwait(false);
        await context.LeaveBankAsync(cancellationToken).ConfigureAwait(false);
        SeekHouses();
    }

    private bool HoldsUnsold(CharacterState state)
    {
        return _own.Any(own => state.Inventory.Values.Where(stack => stack.ItemId == own.Key && !stack.IsWorn).Sum(stack => stack.Quantity) > own.Value);
    }

    private async Task GiveBackAsync(BotContext context, CancellationToken cancellationToken)
    {
        var bags = context.State.Inventory.Values.Where(stack => !stack.IsWorn && _own.ContainsKey(stack.ItemId)).GroupBy(stack => stack.ItemId).ToList();

        // Items the bags held none of go back in one request, as the client's list; the others by their number.
        var whole = bags.Where(stacks => _own[stacks.Key] is 0).SelectMany(stacks => stacks).Select(stack => stack.Uid).ToList();

        if (whole.Count > 0)
        {
            await context.DepositAsync(whole, 0, cancellationToken).ConfigureAwait(false);
            await Task.Delay(context.Delays.Display, context.Time, cancellationToken).ConfigureAwait(false);
        }

        foreach (var stacks in bags.Where(stacks => _own[stacks.Key] > 0))
        {
            var surplus = stacks.Sum(stack => stack.Quantity) - _own[stacks.Key];

            foreach (var stack in stacks.OrderByDescending(stack => stack.Quantity))
            {
                var quantity = Math.Min(surplus, stack.Quantity);

                if (quantity <= 0 || await context.PutInStorageAsync(stack.Uid, quantity, cancellationToken).ConfigureAwait(false) is not StorageMoveOutcome.Moved)
                    break;

                surplus -= quantity;
                await Task.Delay(context.Delays.Display, context.Time, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private async Task TakeOutAsync(BotContext context, CancellationToken cancellationToken)
    {
        var state = context.State;
        var sought = Sought(state);
        var free = (long)state.MaxWeight - state.Weight;
        var whole = new List<int>();
        var parts = new List<(int Uid, int ItemId, int Quantity)>();
        var chosen = new Dictionary<AuctionHouseKind, int>();

        _floor = 0;
        _emptied = true;

        foreach (var (itemId, kind, value, stacks) in sought)
        {
            // Each item makes a lot at least: more than the house takes would only go back.
            if (chosen.GetValueOrDefault(kind) >= AuctionHouses.MostLots)
            {
                _emptied = false;
                continue;
            }

            var weight = _filter.WeightOf(itemId);
            var complete = true;

            foreach (var stack in stacks)
            {
                var wanted = (int)Math.Min(stack.Quantity, (long)LotsLeft(itemId) * LotOf(stack.Quantity));
                var fitting = weight <= 0 ? wanted : (int)Math.Min(wanted, free / weight);

                complete = fitting == wanted;

                // What does not fit whole comes in lots: a rest under a lot would sell for less.
                if (!complete && fitting > 0)
                    fitting -= fitting % LotOf(fitting);

                if (fitting > 0)
                {
                    if (fitting == stack.Quantity)
                        whole.Add(stack.Uid);
                    else
                        parts.Add((stack.Uid, itemId, fitting));

                    free -= (long)fitting * weight;
                    _own.TryAdd(itemId, state.Inventory.Values.Where(held => held.ItemId == itemId && !held.IsWorn).Sum(held => held.Quantity));
                    _drawn[itemId] = complete ? int.MaxValue : _sold.GetValueOrDefault(itemId).Lots;
                    SellLog.Took(context.Log, state.Key.CharacterId, fitting, itemId);
                }

                if (!complete)
                    break;
            }

            chosen[kind] = chosen.GetValueOrDefault(kind) + 1;

            if (!complete)
            {
                _floor = value;
                _emptied = false;
                break;
            }
        }

        if (whole.Count > 0)
            await context.TakeFromBankAsync(whole, cancellationToken).ConfigureAwait(false);

        foreach (var (uid, _, quantity) in parts)
        {
            await Task.Delay(context.Delays.Display, context.Time, cancellationToken).ConfigureAwait(false);
            await context.TakeFromStorageAsync(uid, quantity, cancellationToken).ConfigureAwait(false);
        }

        if (whole.Count + parts.Count > 0)
        {
            _noRoom = false;

            return;
        }

        // Nothing fits: the bags' own lots are sold first, whatever they are worth, and the bank is tried once more.
        _bankOver = sought.Count is 0 || _noRoom;
        _noRoom = sought.Count > 0;
        _floor = 0;
    }

    private List<(int ItemId, AuctionHouseKind Kind, long Value, List<StorageItem> Stacks)> Sought(CharacterState state)
    {
        var sought = new List<(int ItemId, AuctionHouseKind Kind, long Value, List<StorageItem> Stacks)>();

        foreach (var stored in (state.Storage?.Stacks.Values ?? []).GroupBy(stack => stack.ItemId))
        {
            var itemId = stored.Key;
            var stacks = stored.OrderByDescending(stack => stack.Quantity).ToList();
            var held = Stacks(state, itemId).Sum(stack => stack.Quantity);
            var value = LotValue(state, itemId, stacks[0].Quantity);

            if (!IsSellable(state, itemId) || !IsDear(state, itemId, value) || (_drawn.TryGetValue(itemId, out var lots) && _sold.GetValueOrDefault(itemId).Lots <= lots))
                continue;

            if (Math.Min(stacks[0].Quantity, FreeOf(itemId, stacks.Sum(stack => stack.Quantity) + held)) < (int)_settings.SmallestLot)
                continue;

            foreach (var kind in Enum.GetValues<AuctionHouseKind>().Where(kind => IsFor(itemId, kind) && !_full.ContainsKey(kind)))
                sought.Add((itemId, kind, value, stacks));
        }

        return [.. sought.OrderByDescending(item => item.Value).ThenBy(item => item.ItemId)];
    }

    private void LeaveUnsold(BotContext context, int itemId, UnsoldReason reason)
    {
        _unsold[itemId] = reason;
        SellLog.Unsold(context.Log, context.State.Key.CharacterId, itemId, reason);
    }

    private void End(BotContext context)
    {
        foreach (var kept in Held(context.State).Where(IsWellRolled).Select(stack => stack.ItemId).Distinct())
            LeaveUnsold(context, kept, UnsoldReason.WellRolled);

        foreach (var held in Held(context.State).Where(stack => IsSellable(context.State, stack.ItemId) && _spare(stack.ItemId) < (int)_settings.SmallestLot).Select(stack => stack.ItemId).Distinct().ToList())
            LeaveUnsold(context, held, UnsoldReason.Held);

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
            Warnings =
            [
                .. _full.Select(full => GameText.Of(SellTexts.Text($"WarningFull{full.Key}"), GameTextValue.Number(full.Value))),
                .. _sources.Length > 0 && !_asksSources ? [GameText.Of(SellTexts.Text("WarningNoSources"))] : Array.Empty<GameText>(),
                .. _noRoom && _bankOver ? [GameText.Of(SellTexts.Text("WarningNoRoom"))] : Array.Empty<GameText>(),
                .. _unsold.Select(left => GameText.Of(SellTexts.Text($"Warning{left.Value}"), GameTextValue.Item(left.Key))),
            ],
        };
    }
}
