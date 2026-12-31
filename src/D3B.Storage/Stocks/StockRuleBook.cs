using D3B.Bot.Stocks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace D3B.Storage.Stocks;

/// <summary>Keeps the owner's rules on what may leave (D750): each change holds at once, and is written before it returns.</summary>
public sealed class StockRuleBook : IDisposable
{
    private readonly IDbContextFactory<StorageContext> _contexts;
    private readonly StockGuard _guard;
    private readonly ILogger<StockRuleBook> _log;
    private readonly SemaphoreSlim _writing = new(1, 1);

    /// <summary>Initializes a new instance of the <see cref="StockRuleBook"/> class.</summary>
    /// <param name="contexts">Opens the database.</param>
    /// <param name="guard">What holds the rules.</param>
    /// <param name="log">The log.</param>
    public StockRuleBook(IDbContextFactory<StorageContext> contexts, StockGuard guard, ILogger<StockRuleBook> log)
    {
        _contexts = contexts;
        _guard = guard;
        _log = log;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _writing.Dispose();
    }

    /// <summary>Takes back what the database kept.</summary>
    /// <param name="cancellationToken">Stops the read.</param>
    /// <returns>A task that completes once read.</returns>
    public async Task LoadAsync(CancellationToken cancellationToken)
    {
        var context = await _contexts.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        await using (context.ConfigureAwait(false))
            _guard.Use(await context.StockRules.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false));
    }

    /// <summary>Adds a rule after the others, in place of the one of the same item, use and place if there is one.</summary>
    /// <param name="rule">The rule, whatever its id.</param>
    /// <returns>Whether it was written; it holds until D3B closes even if not.</returns>
    public Task<bool> AddAsync(StockRule rule)
    {
        ArgumentNullException.ThrowIfNull(rule);

        return ChangeAsync(rules =>
        {
            var same = rules.FindIndex(other => other with { Id = 0, Quantity = 0, CreatedAt = default } == rule with { Id = 0, Quantity = 0, CreatedAt = default });

            if (same < 0)
                rules.Add(rule);
            else
                rules[same] = rule;
        });
    }

    /// <summary>Drops a rule.</summary>
    /// <param name="id">Its id.</param>
    /// <returns>Whether it was written.</returns>
    public Task<bool> RemoveAsync(int id)
    {
        return ChangeAsync(rules => rules.RemoveAll(rule => rule.Id == id));
    }

    /// <summary>Has a reservation served before the one of the same item above it.</summary>
    /// <param name="id">Its id.</param>
    /// <returns>Whether it was written.</returns>
    public Task<bool> RaiseAsync(int id)
    {
        return ChangeAsync(rules =>
        {
            var at = rules.FindIndex(rule => rule.Id == id);
            var above = at < 0 ? -1 : rules.FindLastIndex(at, at + 1, rule => rule.Id != id && rule.Kind is StockRuleKind.Reserve && rule.ItemId == rules[at].ItemId);

            if (above >= 0)
                (rules[at], rules[above]) = (rules[above], rules[at]);
        });
    }

    // Few by nature: the whole list is written again, its ids its order.
    private async Task<bool> ChangeAsync(Action<List<StockRule>> change)
    {
        await _writing.WaitAsync().ConfigureAwait(false);

        try
        {
            var rules = _guard.Rules.ToList();

            change(rules);
            rules = [.. rules.Select((rule, index) => rule with { Id = index + 1 })];
            _guard.Use(rules);

            var context = await _contexts.CreateDbContextAsync().ConfigureAwait(false);

            await using (context.ConfigureAwait(false))
            {
                var transaction = await context.Database.BeginTransactionAsync().ConfigureAwait(false);

                await using (transaction.ConfigureAwait(false))
                {
                    await context.StockRules.ExecuteDeleteAsync().ConfigureAwait(false);
                    context.StockRules.AddRange(rules);
                    await context.SaveChangesAsync().ConfigureAwait(false);
                    await transaction.CommitAsync().ConfigureAwait(false);
                }
            }

            return true;
        }
        catch (Exception exception) when (exception is DbUpdateException or System.Data.Common.DbException or IOException)
        {
            StorageLog.RulesFailed(_log, exception);

            return false;
        }
        finally
        {
            _writing.Release();
        }
    }
}
