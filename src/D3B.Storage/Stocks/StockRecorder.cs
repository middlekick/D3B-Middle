using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Text.Json;
using D3B.Bot.Characters;
using D3B.Bot.Prices;
using D3B.Bot.Runtime;
using D3B.Bot.Stocks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace D3B.Storage.Stocks;

/// <summary>Keeps what each place holds, the lots on sale and what it was all worth each day (D746 to D748).</summary>
/// <remarks>
/// It looks at the bots every few seconds: the bags change at each fight, and are written once a minute, a storage as it is seen.
/// A write that fails is logged and made again at the next look, with what is known then.
/// </remarks>
internal sealed class StockRecorder : BackgroundService
{
    private static readonly TimeSpan _pollEvery = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan _writeBagsEvery = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan _reckonEvery = TimeSpan.FromMinutes(5);

    private readonly IDbContextFactory<StorageContext> _contexts;
    private readonly StockBook _book;
    private readonly WealthBook _wealth;
    private readonly PriceBook _prices;
    private readonly IServiceProvider _services;
    private readonly TimeProvider _time;
    private readonly ILogger<StockRecorder> _log;
    private readonly Dictionary<CharacterKey, (ImmutableSortedDictionary<int, InventoryItem> Bags, long Kamas)> _carried = [];
    private ImmutableDictionary<StockKey, KnownStock> _writtenStocks = ImmutableDictionary<StockKey, KnownStock>.Empty;
    private ImmutableDictionary<(long, int), KnownLot> _writtenLots = ImmutableDictionary<(long, int), KnownLot>.Empty;
    private DateTimeOffset _bagsWrittenAt;
    private DateTimeOffset _reckonedAt;
    private (int Stocks, int Prices, DateOnly Day) _reckoned = (-1, -1, default);

    public StockRecorder(IDbContextFactory<StorageContext> contexts, StockBook book, WealthBook wealth, PriceBook prices, IServiceProvider services, TimeProvider time, ILogger<StockRecorder> log)
    {
        _contexts = contexts;
        _book = book;
        _wealth = wealth;
        _prices = prices;
        _services = services;
        _time = time;
        _log = log;
    }

    private static string NameOf(StockKey key)
    {
        return $"{(int)key.Place}/{key.AccountId}/{key.CharacterId}";
    }

    /// <summary>Tells what changed a server's wealth since the last day kept.</summary>
    /// <param name="kept">The day, filled.</param>
    /// <param name="wealth">What is owned now.</param>
    /// <param name="prices">The prices now.</param>
    /// <param name="before">The last day kept before, if any.</param>
    internal static void Reckon(KeptWealth kept, Wealth wealth, PriceSheet prices, KeptWealth? before)
    {
        (kept.Kamas, kept.Stocks, kept.Lots) = (wealth.Kamas, wealth.Stocks, wealth.Lots);

        var priced = wealth.Items.Keys.Where(prices.Prices.ContainsKey).ToDictionary(item => item, item => prices.Prices[item]);

        kept.Detail = JsonSerializer.Serialize(new WealthDetail([.. wealth.Places.Select(place => NameOf(place.Key))], wealth.Items.ToDictionary(), priced));

        if (before is null || before.Detail.Length is 0 || JsonSerializer.Deserialize<WealthDetail>(before.Detail) is not { } was)
            return;

        // The prices moved what was owned already; an item without a price then was owned all the same.
        kept.PriceEffect = was.Items.Sum(item => was.Prices.TryGetValue(item.Key, out var former) && prices.Prices.TryGetValue(item.Key, out var now) ? item.Value * (now - former) : 0);
        kept.Found = was.Items.Sum(item => !was.Prices.ContainsKey(item.Key) ? item.Value * prices.Prices.GetValueOrDefault(item.Key) : 0)
            + wealth.Places.Where(place => !was.Places.Contains(NameOf(place.Key))).Sum(place => (place.Kamas ?? 0) + prices.WorthOf(place.Items));
        kept.Change = kept.Total - before.Total;
    }

    /// <summary>Takes back what the database kept.</summary>
    /// <param name="cancellationToken">Stops the read.</param>
    /// <returns>A task that completes once read.</returns>
    public async Task LoadAsync(CancellationToken cancellationToken)
    {
        var context = await _contexts.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        await using (context.ConfigureAwait(false))
        {
            var stocks = await context.Stocks.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);

            _book.Remember(
                stocks.Select(kept => new KnownStock(new StockKey(kept.Place, kept.AccountId, kept.ServerId, kept.CharacterId), (JsonSerializer.Deserialize<Dictionary<int, long>>(kept.Items) ?? []).ToFrozenDictionary(), kept.Kamas, kept.ReadAt)),
                await context.Lots.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false));
            (_writtenStocks, _writtenLots) = (_book.Stocks, _book.Lots);
            _wealth.Show(await context.Wealth.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false));
        }
    }

    /// <summary>Looks at the bots once, and writes what changed; for the tests, which move the clock.</summary>
    /// <param name="isLast">Whether the host stops: everything is written, whatever its age.</param>
    /// <param name="cancellationToken">Stops the writes.</param>
    /// <returns>A task that completes once written.</returns>
    internal async Task PollAsync(bool isLast, CancellationToken cancellationToken)
    {
        var now = _time.GetUtcNow();

        foreach (var bot in _services.GetService<Bots>()?.All ?? [])
        {
            var state = bot.State;

            // Its bags come a moment after it enters: until then it would seem to own nothing.
            if (state.MaxWeight is 0 || (_carried.TryGetValue(state.Key, out var known) && known.Bags == state.Inventory && known.Kamas == state.Kamas))
                continue;

            _carried[state.Key] = (state.Inventory, state.Kamas);
            _book.Carry(state, now);
        }

        var (stocks, lots) = (_book.Stocks, _book.Lots);
        var isBags = isLast || now - _bagsWrittenAt >= _writeBagsEvery;
        var changed = stocks.Values.Where(stock => _writtenStocks.GetValueOrDefault(stock.Key) != stock && (isBags || stock.Key.Place is not (StockPlace.Bags or StockPlace.Worn))).ToList();
        var put = lots.Values.Where(lot => _writtenLots.GetValueOrDefault((lot.AccountId, lot.Uid)) != lot).ToList();
        var gone = _writtenLots.Values.Where(lot => !lots.ContainsKey((lot.AccountId, lot.Uid))).ToList();
        var day = DateOnly.FromDateTime(_time.GetLocalNow().DateTime);
        var isReckoned = _reckoned == (_book.Version, _prices.Version, day) || stocks.IsEmpty || (!isLast && _reckoned.Day == day && now - _reckonedAt < _reckonEvery);

        if (changed.Count + put.Count + gone.Count is 0 && isReckoned)
            return;

        var context = await _contexts.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        await using (context.ConfigureAwait(false))
        {
            foreach (var stock in changed)
            {
                var key = stock.Key;
                var kept = await context.Stocks.FindAsync([key.Place, key.AccountId, key.ServerId, key.CharacterId], cancellationToken).ConfigureAwait(false);

                if (kept is null)
                    context.Stocks.Add(kept = new KeptStock { Place = key.Place, AccountId = key.AccountId, ServerId = key.ServerId, CharacterId = key.CharacterId });

                (kept.Items, kept.Kamas, kept.ReadAt) = (JsonSerializer.Serialize(stock.Items), stock.Kamas, stock.At);
            }

            context.Lots.RemoveRange(gone);
            context.Lots.UpdateRange(put.Where(lot => _writtenLots.ContainsKey((lot.AccountId, lot.Uid))));
            context.Lots.AddRange(put.Where(lot => !_writtenLots.ContainsKey((lot.AccountId, lot.Uid))));

            if (!isReckoned)
                await ReckonAsync(context, day, cancellationToken).ConfigureAwait(false);

            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            if (!isReckoned)
            {
                _wealth.Show(await context.Wealth.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false));
                (_reckoned, _reckonedAt) = ((_book.Version, _prices.Version, day), now);
            }
        }

        _writtenStocks = _writtenStocks.SetItems(changed.Select(stock => KeyValuePair.Create(stock.Key, stock)));
        _writtenLots = lots;

        if (isBags)
            _bagsWrittenAt = now;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(_pollEvery, _time);

        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
                await TryAsync(false, stoppingToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            await TryAsync(true, CancellationToken.None).ConfigureAwait(false);
        }
    }

    private async Task TryAsync(bool isLast, CancellationToken cancellationToken)
    {
        try
        {
            await PollAsync(isLast, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            StorageLog.StocksFailed(_log, exception);
        }
    }

    // The day under way is written again as it goes: what it ends on is what stays.
    private async Task ReckonAsync(StorageContext context, DateOnly day, CancellationToken cancellationToken)
    {
        foreach (var server in _book.Stocks.Keys.Select(key => key.ServerId).Distinct())
        {
            var prices = _prices.For(server);
            var kept = await context.Wealth.FindAsync([day, server], cancellationToken).ConfigureAwait(false);
            var before = await context.Wealth.Where(former => former.ServerId == server && former.Day < day).OrderByDescending(former => former.Day).Take(2).ToListAsync(cancellationToken).ConfigureAwait(false);

            // Without prices, everything owned would seem lost.
            if (prices.Prices.Count is 0)
                continue;

            if (kept is null)
                context.Wealth.Add(kept = new KeptWealth { Day = day, ServerId = server });

            Reckon(kept, Wealth.Of(_book, server, prices), prices, before.FirstOrDefault());

            if (before.Count > 1)
                before[1].Detail = "";
        }
    }
}
