using System.Threading.Channels;
using D3B.Bot.Archmonsters;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace D3B.Storage.Archmonsters;

/// <summary>Keeps where each archmonster was last seen, for the archmonsters' tab and the tours of the next runs (D710).</summary>
/// <remarks>
/// As the prices' recorder does (D654): read back before the host starts, a sighting queued on the connection's thread and
/// written by the recorder's own loop. A write that fails is logged.
/// </remarks>
internal sealed class ArchmonsterRecorder : BackgroundService
{
    private readonly IDbContextFactory<StorageContext> _contexts;
    private readonly ArchmonsterSightings _sightings;
    private readonly ILogger<ArchmonsterRecorder> _log;
    private readonly Channel<(ArchmonsterSighting? Sighting, TaskCompletionSource? Written)> _queue = Channel.CreateUnbounded<(ArchmonsterSighting?, TaskCompletionSource?)>(new UnboundedChannelOptions { SingleReader = true });

    public ArchmonsterRecorder(IDbContextFactory<StorageContext> contexts, ArchmonsterSightings sightings, ILogger<ArchmonsterRecorder> log)
    {
        _contexts = contexts;
        _sightings = sightings;
        _log = log;
        _sightings.Seen += OnSeen;
    }

    /// <summary>Takes back what the database kept.</summary>
    /// <param name="cancellationToken">Stops the read.</param>
    /// <returns>A task that completes once read.</returns>
    public async Task LoadAsync(CancellationToken cancellationToken)
    {
        var context = await _contexts.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        await using (context.ConfigureAwait(false))
        {
            foreach (var kept in await context.Archmonsters.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false))
                _sightings.Remember(new ArchmonsterSighting(kept.MonsterId, kept.MapId, kept.SeenAt, kept.GroupLevel, kept.GroupSize));
        }
    }

    /// <summary>Waits until every sighting so far is written.</summary>
    /// <returns>A task that completes once written, or failed and logged.</returns>
    internal async Task WrittenAsync()
    {
        var written = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        _queue.Writer.TryWrite((null, written));

        await written.Task.ConfigureAwait(false);
    }

    public override void Dispose()
    {
        _sightings.Seen -= OnSeen;
        base.Dispose();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var (sighting, written) in _queue.Reader.ReadAllAsync(stoppingToken).ConfigureAwait(false))
        {
            try
            {
                if (sighting is not null)
                    await WriteAsync(sighting, stoppingToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                StorageLog.ArchmonstersFailed(_log, exception);
            }

            written?.SetResult();
        }
    }

    private void OnSeen(ArchmonsterSighting sighting)
    {
        _queue.Writer.TryWrite((sighting, null));
    }

    private async Task WriteAsync(ArchmonsterSighting sighting, CancellationToken cancellationToken)
    {
        var context = await _contexts.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        await using (context.ConfigureAwait(false))
        {
            if (await context.Archmonsters.FindAsync([sighting.MonsterId], cancellationToken).ConfigureAwait(false) is not { } kept)
                context.Archmonsters.Add(kept = new KeptArchmonster { MonsterId = sighting.MonsterId });

            (kept.MapId, kept.SeenAt, kept.GroupLevel, kept.GroupSize) = (sighting.MapId, sighting.At, sighting.GroupLevel, sighting.GroupSize);
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }
}
