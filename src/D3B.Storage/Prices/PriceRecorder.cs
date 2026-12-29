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

    private readonly IDbContextFactory<StorageContext> _contexts;
    private readonly PriceBook _prices;
    private readonly ILogger<PriceRecorder> _log;
    private readonly Channel<(DateOnly Day, TaskCompletionSource? Written)> _queue = Channel.CreateUnbounded<(DateOnly, TaskCompletionSource?)>(new UnboundedChannelOptions { SingleReader = true });

    public PriceRecorder(IDbContextFactory<StorageContext> contexts, PriceBook prices, ILogger<PriceRecorder> log)
    {
        _contexts = contexts;
        _prices = prices;
        _log = log;
        _prices.Learned += OnLearned;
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
                    _prices.Remember(day.Day, items.ToFrozenDictionary());
            }

            return days.Count;
        }
    }

    /// <summary>Waits until every day learned so far is written.</summary>
    /// <returns>A task that completes once written, or failed and logged.</returns>
    internal async Task WrittenAsync()
    {
        var written = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        _queue.Writer.TryWrite((default, written));

        await written.Task.ConfigureAwait(false);
    }

    public override void Dispose()
    {
        _prices.Learned -= OnLearned;
        base.Dispose();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var batch = new HashSet<DateOnly>();
        var waiting = new List<TaskCompletionSource>();

        while (await _queue.Reader.WaitToReadAsync(stoppingToken).ConfigureAwait(false))
        {
            while (_queue.Reader.TryRead(out var item))
            {
                if (item.Written is { } written)
                    waiting.Add(written);
                else
                    batch.Add(item.Day);
            }

            try
            {
                if (batch.Count > 0)
                    await WriteAsync(batch, stoppingToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                StorageLog.PricesFailed(_log, exception);
            }

            batch.Clear();

            foreach (var written in waiting)
                written.SetResult();

            waiting.Clear();
        }
    }

    private void OnLearned(DateOnly day)
    {
        _queue.Writer.TryWrite((day, null));
    }

    private async Task WriteAsync(HashSet<DateOnly> batch, CancellationToken cancellationToken)
    {
        var context = await _contexts.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        await using (context.ConfigureAwait(false))
        {
            foreach (var day in batch)
            {
                if (_prices.Of(day) is not { } prices)
                    continue;

                if (await context.Prices.FindAsync([day], cancellationToken).ConfigureAwait(false) is not { } kept)
                    context.Prices.Add(kept = new KeptPrices { Day = day });

                kept.Items = JsonSerializer.Serialize(prices.OrderBy(pair => pair.Key).ToDictionary());
            }

            var oldest = batch.Max().AddDays(-MostDays);

            await context.Prices.Where(kept => kept.Day < oldest).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }
}
