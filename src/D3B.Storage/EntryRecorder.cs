using System.Threading.Channels;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;

namespace D3B.Storage;

/// <summary>Writes what a book notes one after another, each a row of its own (D718, D786).</summary>
/// <remarks>Queued on the connection's thread and written by the recorder's own loop. A write that fails is logged, and the next goes on.</remarks>
/// <typeparam name="T">What is noted.</typeparam>
internal abstract class EntryRecorder<T> : BackgroundService
    where T : class
{
    private readonly Channel<(T? Entry, TaskCompletionSource? Written)> _queue = Channel.CreateUnbounded<(T?, TaskCompletionSource?)>(new UnboundedChannelOptions { SingleReader = true });

    /// <summary>Gets what opens the database.</summary>
    protected IDbContextFactory<StorageContext> Contexts { get; }

    /// <summary>Initializes a new instance of the <see cref="EntryRecorder{T}"/> class.</summary>
    /// <param name="contexts">Opens the database.</param>
    protected EntryRecorder(IDbContextFactory<StorageContext> contexts)
    {
        Contexts = contexts;
    }

    /// <summary>Waits until everything noted so far is written.</summary>
    /// <returns>A task that completes once written, or failed and logged.</returns>
    internal async Task WrittenAsync()
    {
        var written = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        _queue.Writer.TryWrite((null, written));

        await written.Task.ConfigureAwait(false);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var (entry, written) in _queue.Reader.ReadAllAsync(stoppingToken).ConfigureAwait(false))
        {
            if (entry is not null)
            {
                try
                {
                    await WriteAsync(entry, stoppingToken).ConfigureAwait(false);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    Failed(exception);
                }
            }

            written?.SetResult();
        }
    }

    /// <summary>Queues what was noted.</summary>
    /// <param name="entry">It.</param>
    protected void Queue(T entry)
    {
        _queue.Writer.TryWrite((entry, null));
    }

    /// <summary>Gives its row.</summary>
    /// <param name="entry">What was noted.</param>
    /// <returns>The row.</returns>
    protected abstract object RowOf(T entry);

    /// <summary>Logs a write that failed.</summary>
    /// <param name="exception">Why.</param>
    protected abstract void Failed(Exception exception);

    private async Task WriteAsync(T entry, CancellationToken cancellationToken)
    {
        var context = await Contexts.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        await using (context.ConfigureAwait(false))
        {
            context.Add(RowOf(entry));
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }
}
