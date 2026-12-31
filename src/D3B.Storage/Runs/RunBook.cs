using D3B.Bot.Activities;
using Microsoft.EntityFrameworkCore;

namespace D3B.Storage.Runs;

/// <summary>The runs D3B kept, which the app's statistics read (D146).</summary>
/// <remarks>Read whole once the database opens, then only the runs written (D739): the app reads it every refresh, and its version tells it they changed.</remarks>
public sealed class RunBook
{
    private readonly IDbContextFactory<StorageContext> _contexts;
    private volatile Snapshot _snapshot = new([], 0);

    /// <summary>Gets the runs, the latest begun first.</summary>
    public IReadOnlyList<RunRecord> Runs => _snapshot.Runs;

    /// <summary>Gets a number that changes each time the runs are read again.</summary>
    public int Version => _snapshot.Version;

    /// <summary>Initializes a new instance of the <see cref="RunBook"/> class.</summary>
    /// <param name="contexts">Opens the database.</param>
    public RunBook(IDbContextFactory<StorageContext> contexts)
    {
        _contexts = contexts;
    }

    /// <summary>Ends the runs D3B was closed or cut before writing the end of, when they were last seen: as the database opens, no run goes on (D673).</summary>
    /// <param name="cancellationToken">Stops the write.</param>
    /// <returns>The runs cut, closed.</returns>
    public async Task<IReadOnlyList<RunRecord>> CloseAsync(CancellationToken cancellationToken)
    {
        var context = await _contexts.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        await using (context.ConfigureAwait(false))
        {
            var open = await context.Runs.Where(run => run.Outcome == null).ToListAsync(cancellationToken).ConfigureAwait(false);

            foreach (var run in open)
            {
                run.EndedAt = run.LastAt;
                run.Outcome = ActivityOutcome.Stopped;
                run.Reasons = [RunReason.Of(ActivityRun.CutShort), .. run.Reasons];
            }

            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            return open;
        }
    }

    /// <summary>Reads again the runs written, and them only: a year of them is not read for one that goes on (D739).</summary>
    /// <param name="ids">The runs' identifiers.</param>
    /// <param name="cancellationToken">Stops the read.</param>
    /// <returns>A task that completes once read.</returns>
    public async Task LoadAsync(IReadOnlyCollection<int> ids, CancellationToken cancellationToken)
    {
        var context = await _contexts.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        await using (context.ConfigureAwait(false))
        {
            var written = await context.Runs.AsNoTracking().Where(run => ids.Contains(run.Id)).ToListAsync(cancellationToken).ConfigureAwait(false);

            Show(_snapshot.Runs.Where(run => !ids.Contains(run.Id)).Concat(written));
        }
    }

    /// <summary>Reads the runs again.</summary>
    /// <param name="cancellationToken">Stops the read.</param>
    /// <returns>A task that completes once read.</returns>
    public async Task LoadAsync(CancellationToken cancellationToken)
    {
        var context = await _contexts.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        await using (context.ConfigureAwait(false))
        {
            var runs = await context.Runs.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);

            Show(runs);
        }
    }

    // SQLite orders no time with its offset: they are few enough to order here. The recorder alone writes once the host runs.
    private void Show(IEnumerable<RunRecord> runs)
    {
        _snapshot = new Snapshot([.. runs.OrderByDescending(run => run.StartedAt).ThenByDescending(run => run.Id)], _snapshot.Version + 1);
    }

    private sealed record Snapshot(IReadOnlyList<RunRecord> Runs, int Version);
}
