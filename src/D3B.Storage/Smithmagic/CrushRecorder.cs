using System.Collections.Immutable;
using System.Text.Json;
using System.Threading.Channels;
using D3B.Bot.Smithmagic;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace D3B.Storage.Smithmagic;

/// <summary>Keeps every item crushed (D718).</summary>
/// <remarks>As the prices' recorder does (D654): read back before the host starts, a crush queued on the connection's thread and written by the recorder's own loop. A write that fails is logged.</remarks>
internal sealed class CrushRecorder : BackgroundService
{
    private readonly IDbContextFactory<StorageContext> _contexts;
    private readonly CrushBook _book;
    private readonly ILogger<CrushRecorder> _log;
    private readonly Channel<(Crush? Crush, TaskCompletionSource? Written)> _queue = Channel.CreateUnbounded<(Crush?, TaskCompletionSource?)>(new UnboundedChannelOptions { SingleReader = true });

    public CrushRecorder(IDbContextFactory<StorageContext> contexts, CrushBook book, ILogger<CrushRecorder> log)
    {
        _contexts = contexts;
        _book = book;
        _log = log;
        _book.Crushed += OnCrushed;
    }

    private static ImmutableSortedDictionary<int, int> Read(string json)
    {
        return JsonSerializer.Deserialize<ImmutableSortedDictionary<int, int>>(json) ?? ImmutableSortedDictionary<int, int>.Empty;
    }

    /// <summary>Takes back what the database kept.</summary>
    /// <param name="cancellationToken">Stops the read.</param>
    /// <returns>A task that completes once read.</returns>
    public async Task LoadAsync(CancellationToken cancellationToken)
    {
        var context = await _contexts.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        await using (context.ConfigureAwait(false))
        {
            var kept = await context.Crushes.AsNoTracking().OrderBy(crush => crush.Id).ToListAsync(cancellationToken).ConfigureAwait(false);

            _book.Remember(kept.Select(crush => new Crush(crush.ServerId, crush.ItemId, crush.Level, crush.At, crush.Count, Read(crush.Lines), crush.Least, crush.Most, Read(crush.Runes), crush.Worth, crush.Price)));
        }
    }

    /// <summary>Waits until every item crushed so far is written.</summary>
    /// <returns>A task that completes once written, or failed and logged.</returns>
    internal async Task WrittenAsync()
    {
        var written = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        _queue.Writer.TryWrite((null, written));

        await written.Task.ConfigureAwait(false);
    }

    public override void Dispose()
    {
        _book.Crushed -= OnCrushed;
        base.Dispose();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var (crush, written) in _queue.Reader.ReadAllAsync(stoppingToken).ConfigureAwait(false))
        {
            if (crush is not null)
            {
                try
                {
                    await WriteAsync(crush, stoppingToken).ConfigureAwait(false);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    StorageLog.CrushesFailed(_log, exception);
                }
            }

            written?.SetResult();
        }
    }

    private void OnCrushed(Crush crush)
    {
        _queue.Writer.TryWrite((crush, null));
    }

    private async Task WriteAsync(Crush crush, CancellationToken cancellationToken)
    {
        var context = await _contexts.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        await using (context.ConfigureAwait(false))
        {
            context.Crushes.Add(new KeptCrush
            {
                ServerId = crush.ServerId,
                ItemId = crush.ItemId,
                Level = crush.Level,
                At = crush.At,
                Count = crush.Count,
                Lines = JsonSerializer.Serialize(crush.Lines),
                Least = crush.Least,
                Most = crush.Most,
                Runes = JsonSerializer.Serialize(crush.Runes),
                Worth = crush.Worth,
                Price = crush.Price,
            });
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }
}
