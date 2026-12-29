using System.Threading.Channels;
using D3B.Bot.TreasureHunts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace D3B.Storage.TreasureHunts;

/// <summary>Keeps the maps the treasure hunts' clues were found on, so that a clue the player found once is found again (D660).</summary>
/// <remarks>
/// As the prices' recorder does (D654): read back before the host starts, a place learned queued on the connection's thread and
/// written by the recorder's own loop. A write that fails is logged.
/// </remarks>
internal sealed class ClueRecorder : BackgroundService
{
    private readonly IDbContextFactory<StorageContext> _contexts;
    private readonly ClueBook _clues;
    private readonly ILogger<ClueRecorder> _log;
    private readonly Channel<(KeptClue? Clue, TaskCompletionSource? Written)> _queue = Channel.CreateUnbounded<(KeptClue?, TaskCompletionSource?)>(new UnboundedChannelOptions { SingleReader = true });

    public ClueRecorder(IDbContextFactory<StorageContext> contexts, ClueBook clues, ILogger<ClueRecorder> log)
    {
        _contexts = contexts;
        _clues = clues;
        _log = log;
        _clues.Learned += OnLearned;
    }

    /// <summary>Takes back what the database kept.</summary>
    /// <param name="cancellationToken">Stops the read.</param>
    /// <returns>A task that completes once read.</returns>
    public async Task LoadAsync(CancellationToken cancellationToken)
    {
        var context = await _contexts.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        await using (context.ConfigureAwait(false))
        {
            foreach (var clue in await context.Clues.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false))
                _clues.Remember(clue.ClueId, clue.MapId);
        }
    }

    /// <summary>Waits until every place learned so far is written.</summary>
    /// <returns>A task that completes once written, or failed and logged.</returns>
    internal async Task WrittenAsync()
    {
        var written = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        _queue.Writer.TryWrite((null, written));

        await written.Task.ConfigureAwait(false);
    }

    public override void Dispose()
    {
        _clues.Learned -= OnLearned;
        base.Dispose();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var (clue, written) in _queue.Reader.ReadAllAsync(stoppingToken).ConfigureAwait(false))
        {
            try
            {
                if (clue is not null)
                    await WriteAsync(clue, stoppingToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                StorageLog.CluesFailed(_log, exception);
            }

            written?.SetResult();
        }
    }

    private void OnLearned(int clueId, long mapId)
    {
        _queue.Writer.TryWrite((new KeptClue { ClueId = clueId, MapId = mapId }, null));
    }

    // The book raises each place once, those read back never: none is there twice.
    private async Task WriteAsync(KeptClue clue, CancellationToken cancellationToken)
    {
        var context = await _contexts.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        await using (context.ConfigureAwait(false))
        {
            context.Clues.Add(clue);
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }
}
