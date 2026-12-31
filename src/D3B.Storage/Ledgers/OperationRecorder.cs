using System.Collections.Concurrent;
using System.Globalization;
using D3B.Bot.Activities;
using D3B.Bot.Ledgers;
using D3B.Storage.Accounts;
using Microsoft.EntityFrameworkCore;

namespace D3B.Storage.Ledgers;

/// <summary>Keeps the operations of the characters' kamas (D741), when the run recorder looks at the bots: an operation names its run's row.</summary>
/// <remarks>
/// A run's fights of an hour make one row: a year of them each on its own would hide the rest. Nothing leaves the queue before it is
/// written, and an operation written twice is kept once, by its key.
/// </remarks>
internal sealed class OperationRecorder : IDisposable
{
    private static readonly TimeSpan _fightsEvery = TimeSpan.FromMinutes(1);

    private readonly IDbContextFactory<StorageContext> _contexts;
    private readonly KamasBook _kamas;
    private readonly OperationBook _book;
    private readonly AccountBook _accounts;
    private readonly SpendingGate? _spending;
    private readonly ConcurrentQueue<KamasOperation> _queue = new();
    private DateTimeOffset _writtenAt;

    public OperationRecorder(IDbContextFactory<StorageContext> contexts, KamasBook kamas, OperationBook book, AccountBook accounts, SpendingGate? spending = null)
    {
        _contexts = contexts;
        _kamas = kamas;
        _book = book;
        _accounts = accounts;
        _spending = spending;
        _kamas.Noted += _queue.Enqueue;
    }

    private static string KeyOf(KamasOperation operation, int? run)
    {
        return operation.Nature is KamasNature.Fight
            ? string.Create(CultureInfo.InvariantCulture, $"fights-{operation.Character.AccountId}-{operation.Character.CharacterId}-{run ?? 0}-{operation.At.UtcTicks / TimeSpan.TicksPerHour}")
            : operation.Key;
    }

    private static KeptOperation Row(KamasOperation operation, int? run, string key, HashSet<long> known)
    {
        return new KeptOperation
        {
            Key = key,
            At = operation.At,
            AccountId = operation.Character.AccountId,
            CharacterId = operation.Character.CharacterId,
            ServerId = operation.ServerId,
            RunId = run,
            Nature = operation.Nature is KamasNature.Exchange && operation.PartnerId is { } partner && known.Contains(partner) ? KamasNature.OwnExchange : operation.Nature,
            ItemId = operation.ItemId,
            Quantity = operation.Quantity,
            Amount = operation.Amount,
            Purse = operation.Purse,
            PartnerId = operation.PartnerId,
            IsSeen = operation.IsSeen,
        };
    }

    public void Dispose()
    {
        _kamas.Noted -= _queue.Enqueue;
    }

    /// <summary>Reads what was kept, the purses too, so that the first one of a connection tells what moved since, and what the bots spent today (D751).</summary>
    /// <param name="cancellationToken">Stops the read.</param>
    /// <returns>A task that completes once read.</returns>
    public async Task LoadAsync(CancellationToken cancellationToken)
    {
        await _book.LoadAsync(cancellationToken).ConfigureAwait(false);

        var context = await _contexts.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        await using (context.ConfigureAwait(false))
        {
            foreach (var purse in await context.Purses.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false))
                _kamas.Remember(new(purse.AccountId, purse.CharacterId), purse.Kamas);

            if (_spending is null)
                return;

            foreach (var bought in _book.Operations.Where(operation => operation.Nature is KamasNature.Purchase && operation.RunId is not null && operation.At >= _spending.Midnight))
                _spending.Spend(new(bought.AccountId, bought.CharacterId), -bought.Amount);
        }
    }

    /// <summary>Writes what was noted since the last time; fights alone wait a minute.</summary>
    /// <param name="now">The time.</param>
    /// <param name="runOf">Gives a run's row.</param>
    /// <param name="cancellationToken">Stops the write.</param>
    /// <returns>A task that completes once written.</returns>
    public async Task WriteAsync(DateTimeOffset now, Func<ActivityRun, int?> runOf, CancellationToken cancellationToken)
    {
        var noted = _queue.ToArray();

        // The host stopping, none waits.
        if (noted.Length is 0 || (cancellationToken.CanBeCanceled && now - _writtenAt < _fightsEvery && Array.TrueForAll(noted, operation => operation.Nature is KamasNature.Fight)))
            return;

        var context = await _contexts.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        await using (context.ConfigureAwait(false))
        {
            var known = _accounts.Characters.Select(character => character.Id).ToHashSet();
            var keyed = noted.Select(operation => (Operation: operation, Run: operation.Run is { } run ? runOf(run) : null)).Select(pair => (pair.Operation, pair.Run, Key: KeyOf(pair.Operation, pair.Run))).ToList();
            var keys = keyed.Select(pair => pair.Key).Distinct().ToList();
            var kept = await context.Operations.Where(operation => keys.Contains(operation.Key)).ToDictionaryAsync(operation => operation.Key, cancellationToken).ConfigureAwait(false);
            var written = new HashSet<KeptOperation>();

            foreach (var (operation, run, key) in keyed)
            {
                if (!kept.TryGetValue(key, out var row))
                {
                    kept[key] = row = Row(operation, run, key, known);
                    context.Operations.Add(row);
                }
                else if (operation.Nature is KamasNature.Fight)
                {
                    row.At = operation.At;
                    row.Quantity += operation.Quantity;
                    row.Amount += operation.Amount;
                    row.Purse = operation.Purse;
                }

                written.Add(row);
            }

            foreach (var last in noted.Where(operation => operation.Purse is not null).GroupBy(operation => operation.Character).Select(group => group.Last()))
            {
                var purse = await context.Purses.FindAsync([last.Character.AccountId, last.Character.CharacterId], cancellationToken).ConfigureAwait(false);

                if (purse is null)
                    context.Purses.Add(purse = new KeptPurse { AccountId = last.Character.AccountId, CharacterId = last.Character.CharacterId });

                (purse.Kamas, purse.At) = (last.Purse!.Value, last.At);
            }

            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            _book.Show(written);
        }

        // Noted only at the end, and taken here alone: they are the first.
        for (var count = 0; count < noted.Length; count++)
            _queue.TryDequeue(out _);

        _writtenAt = now;
    }
}
