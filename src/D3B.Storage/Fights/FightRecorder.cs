using System.Threading.Channels;
using D3B.Bot.Fights;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace D3B.Storage.Fights;

/// <summary>Keeps the fights told in detail (D803).</summary>
/// <remarks>As the dungeons' recorder does (D774): read back before the host starts, written by the recorder's own loop. A write that fails is logged.</remarks>
internal sealed class FightRecorder : BackgroundService
{
    /// <summary>How long a fight won is kept: long enough to tell how a dungeon usually goes. A defeat is kept for good.</summary>
    internal static readonly TimeSpan WonKept = TimeSpan.FromDays(30);

    private readonly IDbContextFactory<StorageContext> _contexts;
    private readonly TimeProvider _time;
    private readonly FightReports _reports;
    private readonly ILogger<FightRecorder> _log;
    private readonly Channel<(FightReport? Report, TaskCompletionSource? Written)> _queue = Channel.CreateUnbounded<(FightReport?, TaskCompletionSource?)>(new UnboundedChannelOptions { SingleReader = true });

    public FightRecorder(IDbContextFactory<StorageContext> contexts, FightReports reports, TimeProvider time, ILogger<FightRecorder> log)
    {
        _contexts = contexts;
        _reports = reports;
        _time = time;
        _log = log;
        _reports.Noted += OnNoted;
    }

    /// <summary>Takes back what the database kept.</summary>
    /// <param name="cancellationToken">Stops the read.</param>
    /// <returns>A task that completes once read.</returns>
    public async Task LoadAsync(CancellationToken cancellationToken)
    {
        var context = await _contexts.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        await using (context.ConfigureAwait(false))
        {
            var oldest = _time.GetUtcNow() - WonKept;

            foreach (var kept in await context.Fights.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false))
            {
                if (!kept.IsLost && kept.At < oldest)
                    context.Fights.Remove(kept);
                else if (kept.ToReport() is { } report)
                    _reports.Remember(report);
            }

            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Waits until every fight so far is written.</summary>
    /// <returns>A task that completes once written, or failed and logged.</returns>
    internal async Task WrittenAsync()
    {
        var written = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        _queue.Writer.TryWrite((null, written));

        await written.Task.ConfigureAwait(false);
    }

    public override void Dispose()
    {
        _reports.Noted -= OnNoted;
        base.Dispose();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var (report, written) in _queue.Reader.ReadAllAsync(stoppingToken).ConfigureAwait(false))
        {
            try
            {
                if (report is not null)
                    await WriteAsync(report, stoppingToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                StorageLog.FightsFailed(_log, exception);
            }

            written?.SetResult();
        }
    }

    private void OnNoted(FightReport report)
    {
        _queue.Writer.TryWrite((report, null));
    }

    private async Task WriteAsync(FightReport report, CancellationToken cancellationToken)
    {
        var context = await _contexts.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        await using (context.ConfigureAwait(false))
        {
            context.Fights.Add(KeptFight.Of(report));
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }
}
