using System.Text.Json;
using System.Threading.Channels;
using D3B.Bot.Breeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace D3B.Storage.Breeding;

/// <summary>Keeps each account's mounts as last read (D723).</summary>
/// <remarks>As the crushes' recorder does (D718): read back before the host starts, an account queued on the connection's thread and written by the recorder's own loop. A write that fails is logged.</remarks>
internal sealed class BreedingRecorder : BackgroundService
{
    private readonly IDbContextFactory<StorageContext> _contexts;
    private readonly BreedingBook _book;
    private readonly ILogger<BreedingRecorder> _log;
    private readonly Channel<(long AccountId, TaskCompletionSource? Written)> _queue = Channel.CreateUnbounded<(long, TaskCompletionSource?)>(new UnboundedChannelOptions { SingleReader = true });

    public BreedingRecorder(IDbContextFactory<StorageContext> contexts, BreedingBook book, ILogger<BreedingRecorder> log)
    {
        _contexts = contexts;
        _book = book;
        _log = log;
        _book.Changed += OnChanged;
    }

    /// <summary>Takes back what the database kept.</summary>
    /// <param name="cancellationToken">Stops the read.</param>
    /// <returns>A task that completes once read.</returns>
    public async Task LoadAsync(CancellationToken cancellationToken)
    {
        var context = await _contexts.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        await using (context.ConfigureAwait(false))
        {
            foreach (var kept in await context.Stables.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false))
            {
                if (JsonSerializer.Deserialize<Stable>(kept.Mounts) is { } stable)
                    _book.Remember(kept.AccountId, stable);
            }
        }
    }

    /// <summary>Waits until everything read so far is written.</summary>
    /// <returns>A task that completes once written, or failed and logged.</returns>
    internal async Task WrittenAsync()
    {
        var written = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        _queue.Writer.TryWrite((0, written));

        await written.Task.ConfigureAwait(false);
    }

    public override void Dispose()
    {
        _book.Changed -= OnChanged;
        base.Dispose();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var (accountId, written) in _queue.Reader.ReadAllAsync(stoppingToken).ConfigureAwait(false))
        {
            if (_book.Of(accountId) is { } stable)
            {
                try
                {
                    await WriteAsync(accountId, stable, stoppingToken).ConfigureAwait(false);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    StorageLog.MountsFailed(_log, exception);
                }
            }

            written?.SetResult();
        }
    }

    private void OnChanged(long accountId)
    {
        _queue.Writer.TryWrite((accountId, null));
    }

    private async Task WriteAsync(long accountId, Stable stable, CancellationToken cancellationToken)
    {
        var context = await _contexts.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        await using (context.ConfigureAwait(false))
        {
            var kept = await context.Stables.FindAsync([accountId], cancellationToken).ConfigureAwait(false);

            if (kept is null)
                context.Stables.Add(kept = new KeptStable { AccountId = accountId });

            kept.Mounts = JsonSerializer.Serialize(stable);
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }
}
