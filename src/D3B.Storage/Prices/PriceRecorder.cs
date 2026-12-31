using System.Collections.Frozen;
using System.Text.Json;
using System.Threading.Channels;
using D3B.Bot.Prices;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace D3B.Storage.Prices;

/// <summary>Keeps the average prices of the last days, so that the prices' tab says how each moved (D654).</summary>
/// <remarks>
/// As the banks' recorder does (D623): read back before the host starts, a day learned queued on the connection's thread and
/// written by the recorder's own loop. A write that fails is logged. A day's list is some 130 KB: the oldest days go.
/// </remarks>
internal sealed class PriceRecorder : BackgroundService
{
    /// <summary>How many days of prices are kept.</summary>
    internal const int MostDays = 30;

    /// <summary>How many days of what was read in the auction house are kept, one reading a day past <see cref="MostDays"/>.</summary>
    internal const int MostReadingDays = 90;

    private readonly IDbContextFactory<StorageContext> _contexts;
    private readonly PriceBook _prices;
    private readonly TimeProvider _time;
    private readonly ILogger<PriceRecorder> _log;
    private readonly Channel<Learned> _queue = Channel.CreateUnbounded<Learned>(new UnboundedChannelOptions { SingleReader = true });

    public PriceRecorder(IDbContextFactory<StorageContext> contexts, PriceBook prices, TimeProvider time, ILogger<PriceRecorder> log)
    {
        _time = time;
        _contexts = contexts;
        _prices = prices;
        _log = log;
        _prices.Learned += OnLearned;
        _prices.MarketLearned += OnMarketLearned;
    }

    /// <summary>Takes back what the database kept.</summary>
    /// <param name="cancellationToken">Stops the read.</param>
    /// <returns>How many days.</returns>
    public async Task<int> LoadAsync(CancellationToken cancellationToken)
    {
        var context = await _contexts.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        await using (context.ConfigureAwait(false))
        {
            var days = await context.Prices.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);

            foreach (var day in days)
            {
                if (JsonSerializer.Deserialize<Dictionary<int, long>>(day.Items) is { } items)
                    _prices.Remember(day.Day, items.ToFrozenDictionary(), day.ServerId);
            }

            var market = await context.Market.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);

            foreach (var server in market.GroupBy(kept => kept.ServerId))
                _prices.RememberMarket(server.ToDictionary(kept => kept.ItemId, kept => new MarketPrice(kept.ReadAt, PriceHistory.Read(kept.Lots))), server.Key);

            // One reading a day is enough past a month, and none is shown past three.
            var today = DateOnly.FromDateTime(_time.GetLocalNow().DateTime);
            var (month, last) = (today.AddDays(-MostDays), today.AddDays(-MostReadingDays));
            var readings = context.MarketReadings;

            await readings.Where(reading => reading.Day < last || (reading.Day < month && readings.Any(later => later.ServerId == reading.ServerId && later.ItemId == reading.ItemId && later.Day == reading.Day && later.Hour > reading.Hour)))
                .ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);

            return days.Count;
        }
    }

    /// <summary>Waits until every day learned so far is written.</summary>
    /// <returns>A task that completes once written, or failed and logged.</returns>
    internal async Task WrittenAsync()
    {
        var written = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        _queue.Writer.TryWrite(new Learned(Written: written));

        await written.Task.ConfigureAwait(false);
    }

    public override void Dispose()
    {
        _prices.Learned -= OnLearned;
        _prices.MarketLearned -= OnMarketLearned;
        base.Dispose();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var batch = new HashSet<(int Server, DateOnly Day)>();
        var market = new Dictionary<(int Server, int ItemId), MarketPrice>();
        var waiting = new List<TaskCompletionSource>();

        while (await _queue.Reader.WaitToReadAsync(stoppingToken).ConfigureAwait(false))
        {
            while (_queue.Reader.TryRead(out var item))
            {
                if (item.Written is { } written)
                    waiting.Add(written);

                if (item.Day is { } day)
                    batch.Add((item.Server, day));

                foreach (var (itemId, price) in item.Market ?? FrozenDictionary<int, MarketPrice>.Empty)
                    market[(item.Server, itemId)] = price;
            }

            try
            {
                if (batch.Count > 0)
                    await WriteAsync(batch, stoppingToken).ConfigureAwait(false);

                if (market.Count > 0)
                    await WriteAsync(market, stoppingToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                StorageLog.PricesFailed(_log, exception);
            }

            batch.Clear();
            market.Clear();

            foreach (var written in waiting)
                written.SetResult();

            waiting.Clear();
        }
    }

    private void OnLearned(int server, DateOnly day)
    {
        _queue.Writer.TryWrite(new Learned(server, day));
    }

    private void OnMarketLearned(int server, IReadOnlyDictionary<int, MarketPrice> read)
    {
        _queue.Writer.TryWrite(new Learned(server, Market: read));
    }

    private async Task WriteAsync(HashSet<(int Server, DateOnly Day)> batch, CancellationToken cancellationToken)
    {
        var context = await _contexts.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        await using (context.ConfigureAwait(false))
        {
            foreach (var (server, day) in batch)
            {
                if (_prices.Of(day, server) is not { } prices)
                    continue;

                if (await context.Prices.FindAsync([server, day], cancellationToken).ConfigureAwait(false) is not { } kept)
                    context.Prices.Add(kept = new KeptPrices { ServerId = server, Day = day });

                kept.Items = JsonSerializer.Serialize(prices.OrderBy(pair => pair.Key).ToDictionary());
            }

            var oldest = batch.Max(learned => learned.Day).AddDays(-MostDays);

            await context.Prices.Where(kept => kept.Day < oldest).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task WriteAsync(Dictionary<(int Server, int ItemId), MarketPrice> market, CancellationToken cancellationToken)
    {
        var context = await _contexts.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        await using (context.ConfigureAwait(false))
        {
            var known = await context.Market.ToDictionaryAsync(kept => (kept.ServerId, kept.ItemId), cancellationToken).ConfigureAwait(false);

            foreach (var (key, price) in market)
            {
                if (!known.TryGetValue(key, out var kept))
                    context.Market.Add(kept = new KeptMarketPrice { ServerId = key.Server, ItemId = key.ItemId });

                (kept.ReadAt, kept.Lots) = (price.ReadAt, string.Join(',', price.Lots));
            }

            foreach (var hour in market.GroupBy(read => (read.Key.Server, Day: DateOnly.FromDateTime(read.Value.ReadAt.DateTime), read.Value.ReadAt.Hour)))
            {
                var readings = await context.MarketReadings.Where(kept => kept.ServerId == hour.Key.Server && kept.Day == hour.Key.Day && kept.Hour == hour.Key.Hour).ToDictionaryAsync(kept => kept.ItemId, cancellationToken).ConfigureAwait(false);

                foreach (var ((_, itemId), price) in hour)
                {
                    if (!readings.TryGetValue(itemId, out var reading))
                        context.MarketReadings.Add(reading = new KeptMarketReading { ServerId = hour.Key.Server, ItemId = itemId, Day = hour.Key.Day, Hour = hour.Key.Hour });

                    reading.Lots = string.Join(',', price.Lots);
                }
            }

            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    // What the book learned: a day's averages, or prices read in the auction house; or who waits for all that came before to be written.
    private readonly record struct Learned(int Server = 0, DateOnly? Day = null, IReadOnlyDictionary<int, MarketPrice>? Market = null, TaskCompletionSource? Written = null);
}
