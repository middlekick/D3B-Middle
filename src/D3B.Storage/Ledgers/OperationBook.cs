using Microsoft.EntityFrameworkCore;

namespace D3B.Storage.Ledgers;

/// <summary>The operations D3B kept, which the app reads (D741).</summary>
/// <remarks>All in memory, some 200 bytes each: a year of a seller's, a hundred thousand, holds in 20 MB.</remarks>
public sealed class OperationBook
{
    private readonly IDbContextFactory<StorageContext> _contexts;
    private volatile Snapshot _snapshot = new([], 0);

    /// <summary>Gets the operations, the latest first.</summary>
    public IReadOnlyList<KeptOperation> Operations => _snapshot.Operations;

    /// <summary>Gets a number that changes each time they do.</summary>
    public int Version => _snapshot.Version;

    /// <summary>Initializes a new instance of the <see cref="OperationBook"/> class.</summary>
    /// <param name="contexts">Opens the database.</param>
    public OperationBook(IDbContextFactory<StorageContext> contexts)
    {
        _contexts = contexts;
    }

    /// <summary>Reads the operations again.</summary>
    /// <param name="cancellationToken">Stops the read.</param>
    /// <returns>A task that completes once read.</returns>
    public async Task LoadAsync(CancellationToken cancellationToken)
    {
        var context = await _contexts.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        await using (context.ConfigureAwait(false))
        {
            var kept = await context.Operations.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);

            _snapshot = new Snapshot([.. kept.OrderByDescending(operation => operation.At).ThenByDescending(operation => operation.Id)], _snapshot.Version + 1);
        }
    }

    /// <summary>Shows operations just written, new or changed.</summary>
    /// <param name="written">The operations, no longer changed after.</param>
    internal void Show(IReadOnlyCollection<KeptOperation> written)
    {
        var ids = written.Select(operation => operation.Id).ToHashSet();

        _snapshot = new Snapshot([.. written.Concat(_snapshot.Operations.Where(operation => !ids.Contains(operation.Id))).OrderByDescending(operation => operation.At).ThenByDescending(operation => operation.Id)], _snapshot.Version + 1);
    }

    private sealed record Snapshot(IReadOnlyList<KeptOperation> Operations, int Version);
}
