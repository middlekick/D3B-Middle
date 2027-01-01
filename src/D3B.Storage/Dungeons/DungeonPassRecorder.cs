using System.Threading.Channels;
using D3B.Bot.Dungeons;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace D3B.Storage.Dungeons;

/// <summary>Keeps where each archmonster was last seen, for the archmonsters' tab and the tours of the next runs (D774).</summary>
/// <remarks>
/// As the prices' recorder does (D654): read back before the host starts, a pass queued on the connection's thread and
/// written by the recorder's own loop. A write that fails is logged.
/// </remarks>
internal sealed class DungeonPassRecorder : BackgroundService
{
    private readonly IDbContextFactory<StorageContext> _contexts;
    private readonly DungeonPasses _passes;
    private readonly ILogger<DungeonPassRecorder> _log;
    private readonly Channel<(DungeonPass? Pass, TaskCompletionSource? Written)> _queue = Channel.CreateUnbounded<(DungeonPass?, TaskCompletionSource?)>(new UnboundedChannelOptions { SingleReader = true });

    public DungeonPassRecorder(IDbContextFactory<StorageContext> contexts, DungeonPasses passes, ILogger<DungeonPassRecorder> log)
    {
        _contexts = contexts;
        _passes = passes;
        _log = log;
        _passes.Noted += OnNoted;
    }

    /// <summary>Takes back what the database kept.</summary>
    /// <param name="cancellationToken">Stops the read.</param>
    /// <returns>A task that completes once read.</returns>
    public async Task LoadAsync(CancellationToken cancellationToken)
    {
        var context = await _contexts.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        await using (context.ConfigureAwait(false))
        {
            foreach (var kept in await context.DungeonPasses.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false))
                _passes.Remember(kept.ToPass());
        }
    }

    /// <summary>Waits until every pass so far is written.</summary>
    /// <returns>A task that completes once written, or failed and logged.</returns>
    internal async Task WrittenAsync()
    {
        var written = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        _queue.Writer.TryWrite((null, written));

        await written.Task.ConfigureAwait(false);
    }

    public override void Dispose()
    {
        _passes.Noted -= OnNoted;
        base.Dispose();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var (pass, written) in _queue.Reader.ReadAllAsync(stoppingToken).ConfigureAwait(false))
        {
            try
            {
                if (pass is not null)
                    await WriteAsync(pass, stoppingToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                StorageLog.DungeonPassesFailed(_log, exception);
            }

            written?.SetResult();
        }
    }

    private void OnNoted(DungeonPass pass)
    {
        _queue.Writer.TryWrite((pass, null));
    }

    private async Task WriteAsync(DungeonPass pass, CancellationToken cancellationToken)
    {
        var context = await _contexts.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        await using (context.ConfigureAwait(false))
        {
            var kept = KeptDungeonPass.Of(pass);

            context.Entry(kept).State = await context.DungeonPasses.AnyAsync(known => known.Id == pass.Id, cancellationToken).ConfigureAwait(false) ? EntityState.Modified : EntityState.Added;
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }
}
