using System.Collections.Frozen;
using D3B.Bot.Activities;
using D3B.Bot.Banks;
using D3B.Bot.Localization;
using D3B.Bot.Prices;
using D3B.Bot.Runtime;
using D3B.Data;
using D3B.Data.Items;

namespace D3B.Bot.Auctions;

/// <summary>Reads what the items truly sell at in the auction houses, row by row as a player would, buying nothing (D694).</summary>
/// <remarks>
/// In each house it asks which items of each type are on sale, then opens the row of each, the dearest on average first. The price
/// book learns every row the server shows, those the player opens by hand too: the activity only opens them.
/// </remarks>
public sealed class PriceScanActivity : BotActivity
{
    // As the sale's: a house closed under the reading is opened again, three openings in all.
    private const int ClosingsTried = 3;

    // Whoever shows the prices reckons again each time they are settled: every two minutes or so.
    private const int SettledEvery = 200;

    private readonly PriceScanSettings _settings;
    private readonly ItemCatalog _items;
    private readonly PriceBook _prices;
    private readonly FrozenDictionary<AuctionHouseKind, FrozenSet<long>> _maps;
    private readonly RecoveryLadder _openings = new();
    private readonly BusyWait _busy = new();
    private readonly Queue<AuctionHouseKind> _left;
    private readonly List<AuctionHouseKind> _unreached = [];
    private int _read;
    private int _closings;
    private volatile ActivityReport? _report;

    /// <inheritdoc />
    public override ActivityReport? Report => _report;

    /// <inheritdoc />
    public override bool UsesTeleports => _settings.UseZaaps;

    /// <summary>Creates the reading.</summary>
    /// <param name="settings">The profile's settings.</param>
    /// <param name="tables">The game's tables.</param>
    /// <param name="prices">The prices, which tell what was read lately.</param>
    public PriceScanActivity(PriceScanSettings settings, GameTables tables, PriceBook prices)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(tables);
        ArgumentNullException.ThrowIfNull(prices);

        _settings = settings;
        _items = tables.Items;
        _prices = prices;
        _maps = AuctionHouses.MapsOf(tables);
        _left = new Queue<AuctionHouseKind>(settings.Houses);
    }

    private static ActivityException Failure(string message, string key)
    {
        return new ActivityException(message, GameText.Of(SellTexts.Text(key))) { IsFinal = true };
    }

    /// <inheritdoc />
    public override InterruptionResponse OnInterrupted(Interruption reason)
    {
        _busy.Reset();

        return base.OnInterrupted(reason);
    }

    /// <inheritdoc />
    public override async Task<bool> StepAsync(BotContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (await _busy.WaitAsync(context, Failure, cancellationToken).ConfigureAwait(false))
            return true;

        if (!_left.TryPeek(out var kind))
        {
            Publish(GameText.Of(SellTexts.Text("ScanOver"), GameTextValue.Number(_read)));

            return false;
        }

        Publish(GameText.Of(SellTexts.Text("ScanGoing")));

        var outcome = await _openings.TryAsync(
            context,
            "the auction house",
            token => context.OpenAuctionAsync(kind, _maps[kind], _settings.UseZaaps, token),
            opened => opened is BankOutcome.Done or BankOutcome.NoBank,
            cancellationToken).ConfigureAwait(false);

        if (outcome is BankOutcome.NoBank)
        {
            _unreached.Add(_left.Dequeue());

            return true;
        }

        if (outcome is not BankOutcome.Done)
            throw Failure($"The auction house could not be opened, even after the recovery ladder: {outcome}.", "FailScanNotOpened");

        var over = await ReadAsync(context, kind, cancellationToken).ConfigureAwait(false);

        _prices.SettleMarket();
        await Task.Delay(context.Delays.Display, context.Time, cancellationToken).ConfigureAwait(false);
        await context.LeaveBankAsync(cancellationToken).ConfigureAwait(false);

        // What was read is not read again: a house opened again goes on with the rest.
        if (!over && ++_closings < ClosingsTried)
            return true;

        if (!over)
            throw Failure("The auction house closed under the reading, three times.", "FailScanClosed");

        _closings = 0;
        _left.Dequeue();

        return true;
    }

    // Tells whether the house was gone through, rather than closed under the reading.
    private async Task<bool> ReadAsync(BotContext context, AuctionHouseKind kind, CancellationToken cancellationToken)
    {
        if (await ListAsync(context, cancellationToken).ConfigureAwait(false) is not { } items)
            return false;

        var began = context.Time.GetTimestamp();
        var opened = 0;

        for (var index = 0; index < items.Count; index++)
        {
            var perItem = index is 0 ? context.Delays.Display : context.Time.GetElapsedTime(began) / index;

            Publish(
                GameText.Of(SellTexts.Text($"ScanReading{kind}"), GameTextValue.Number((long)Math.Ceiling((perItem * (items.Count - index)).TotalMinutes))),
                new ActivityProgress(GameText.Of(SellTexts.Text("ScanRead")), index, items.Count));

            if (await context.OpenAuctionRowAsync(items[index], opened, cancellationToken).ConfigureAwait(false) is not null)
                _read++;
            else if (context.State.Auction is null)
                return false;

            opened = items[index];

            if (_read % SettledEvery is 0)
                _prices.SettleMarket();

            await Task.Delay(context.Delays.Display, context.Time, cancellationToken).ConfigureAwait(false);
        }

        return true;
    }

    // The items on sale the profile wants read, the dearest first, so that a reading cut short read what counts most.
    private async Task<List<int>?> ListAsync(BotContext context, CancellationToken cancellationToken)
    {
        if (context.State.Auction is not { } house)
            return null;

        var onSale = new HashSet<int>();

        foreach (var type in house.ItemTypes.Where(type => _settings.Types.Count is 0 || _settings.Types.Contains(type)).Order())
        {
            if (await context.AskAuctionTypeAsync(type, cancellationToken).ConfigureAwait(false) is { } listed)
                onSale.UnionWith(listed);
            else if (context.State.Auction is null)
                return null;

            await Task.Delay(context.Delays.Display, context.Time, cancellationToken).ConfigureAwait(false);
        }

        var server = context.State.ServerId;
        var averages = _prices.For(server).Averages;
        var fresh = context.Time.GetUtcNow() - TimeSpan.FromHours(_settings.FreshHours);

        return [.. onSale.Where(IsWanted).OrderByDescending(id => averages.GetValueOrDefault(id)).ThenBy(id => id)];

        bool IsWanted(int itemId)
        {
            return _items.TryGetItem(itemId, out var item)
                && Math.Max(1, (int)item.Level) >= _settings.LeastLevel && item.Level <= _settings.MostLevel
                && averages.GetValueOrDefault(itemId, int.MaxValue) >= _settings.LeastAverage
                && !(_prices.ReadAt(itemId, server) >= fresh);
        }
    }

    private void Publish(GameText doing, ActivityProgress? progress = null)
    {
        _report = new ActivityReport
        {
            Doing = doing,
            Progress = progress,
            Warnings = [.. _unreached.Select(kind => GameText.Of(SellTexts.Text($"WarningUnreached{kind}")))],
        };
    }
}
