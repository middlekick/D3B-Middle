using System.Collections.Immutable;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace D3B.Storage.Events;

/// <summary>What happened while D3B ran, the latest first, kept 90 days (D759).</summary>
/// <remarks>It is noted at once and written behind: what the database refuses still shows until D3B closes.</remarks>
public sealed class EventBook : IHostedService
{
    /// <summary>How many days an event is kept.</summary>
    public const int MostDays = 90;

    /// <summary>How long the same thing happening again is the same event.</summary>
    public static readonly TimeSpan Repeat = TimeSpan.FromMinutes(15);

    private readonly IDbContextFactory<StorageContext> _contexts;
    private readonly TimeProvider _time;
    private readonly ILogger<EventBook> _log;
    private readonly Lock _lock = new();
    private Task _writing = Task.CompletedTask;

    /// <summary>Gets the events, the latest first.</summary>
    public ImmutableArray<KeptEvent> Events { get; private set; } = [];

    /// <summary>Gets a number that changes each time the events do.</summary>
    public int Version { get; private set; }

    /// <summary>Initializes a new instance of the <see cref="EventBook"/> class.</summary>
    /// <param name="contexts">Opens the database.</param>
    /// <param name="time">The clock.</param>
    /// <param name="log">The log.</param>
    public EventBook(IDbContextFactory<StorageContext> contexts, TimeProvider time, ILogger<EventBook> log)
    {
        _contexts = contexts;
        _time = time;
        _log = log;
    }

    /// <summary>Takes back what the database kept, the oldest left out for good.</summary>
    /// <param name="cancellationToken">Stops the read.</param>
    /// <returns>A task that completes once read.</returns>
    public async Task LoadAsync(CancellationToken cancellationToken)
    {
        var context = await _contexts.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        await using (context.ConfigureAwait(false))
        {
            var kept = await context.Events.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);
            var first = _time.GetUtcNow().AddDays(-MostDays);
            var old = kept.Where(one => one.LastAt < first).Select(one => one.Id).ToList();

            if (old.Count > 0)
                await context.Events.Where(one => old.Contains(one.Id)).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);

            lock (_lock)
            {
                Events = [.. kept.Where(one => one.LastAt >= first).OrderByDescending(one => one.Id)];
                Version++;
            }
        }

        // The questions on the prices are not kept once D3B closes (D757): the bots ask again.
        Solve(one => one.Kind is EventKind.ToConfirm);
    }

    /// <summary>Notes something that just happened.</summary>
    /// <param name="happened">What, its id and its times aside.</param>
    /// <returns>Whether it is worth an alert: not the same thing again within a quarter of an hour.</returns>
    public bool Note(KeptEvent happened)
    {
        ArgumentNullException.ThrowIfNull(happened);

        var now = _time.GetUtcNow();

        lock (_lock)
        {
            // The activity went well since: what kept it from it is settled, but for the steps it went on without.
            if (happened.Kind is EventKind.Done)
                Change(one => one.IsOpen && one.Kind is not (EventKind.ToConfirm or EventKind.GivenUp or EventKind.RunningOut) && one.Character == happened.Character && one.Activity == happened.Activity, one => one with { SolvedAt = now });

            if (Events.FirstOrDefault(one => one.IsLike(happened)) is { } last && now - last.LastAt < Repeat)
            {
                Change(one => one.Id == last.Id, one => one with { LastAt = now, Count = one.Count + 1, SolvedAt = null });

                return false;
            }

            var noted = happened with { Id = Events.IsEmpty ? 1 : Events[0].Id + 1, At = now, LastAt = now };

            Events = Events.Insert(0, noted);
            Version++;
            Write([noted], isNew: true);

            return true;
        }
    }

    /// <inheritdoc/>
    public Task StartAsync(CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }

    /// <summary>Lets what was noted last be written, as D3B closes.</summary>
    /// <param name="cancellationToken">Stops the wait.</param>
    /// <returns>A task that completes once it is.</returns>
    public Task StopAsync(CancellationToken cancellationToken)
    {
        return WrittenAsync().WaitAsync(cancellationToken);
    }

    /// <summary>Notes that the player saw them all.</summary>
    public void MarkRead()
    {
        lock (_lock)
            Change(one => !one.IsRead, one => one with { IsRead = true });
    }

    /// <summary>Settles the problems that ask for it no more.</summary>
    /// <param name="which">Which.</param>
    public void Solve(Func<KeptEvent, bool> which)
    {
        lock (_lock)
            Change(one => one.IsOpen && which(one), one => one with { SolvedAt = _time.GetUtcNow(), IsRead = true });
    }

    /// <summary>Waits for what was noted to be written.</summary>
    /// <returns>A task that completes once it is.</returns>
    internal Task WrittenAsync()
    {
        lock (_lock)
            return _writing;
    }

    private void Change(Func<KeptEvent, bool> which, Func<KeptEvent, KeptEvent> how)
    {
        var changed = Events.Where(which).Select(how).ToDictionary(one => one.Id);

        if (changed.Count is 0)
            return;

        Events = [.. Events.Select(one => changed.GetValueOrDefault(one.Id, one))];
        Version++;
        Write([.. changed.Values], isNew: false);
    }

    // One after the other, in the order noted, off the caller's thread.
    private void Write(IReadOnlyList<KeptEvent> events, bool isNew)
    {
        _writing = _writing.ContinueWith(_ => WriteAsync(events, isNew), CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default).Unwrap();
    }

    private async Task WriteAsync(IReadOnlyList<KeptEvent> events, bool isNew)
    {
        try
        {
            var context = await _contexts.CreateDbContextAsync().ConfigureAwait(false);

            await using (context.ConfigureAwait(false))
            {
                if (isNew)
                    context.Events.AddRange(events);
                else
                    context.Events.UpdateRange(events);

                await context.SaveChangesAsync().ConfigureAwait(false);
            }
        }
        catch (Exception exception) when (exception is DbUpdateException or System.Data.Common.DbException or IOException or ObjectDisposedException)
        {
            StorageLog.EventsFailed(_log, exception);
        }
    }
}
