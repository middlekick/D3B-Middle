using System.Collections.Immutable;
using System.Globalization;
using Microsoft.EntityFrameworkCore;

namespace D3B.Storage.Prices;

/// <summary>Gives what an item was read at in the auction house over time (D755).</summary>
/// <remarks>Read from the database when asked: hundreds of thousands of rows are not worth holding for the few items looked at.</remarks>
public sealed class PriceHistory
{
    private readonly IDbContextFactory<StorageContext> _contexts;

    /// <summary>Initializes a new instance of the <see cref="PriceHistory"/> class.</summary>
    /// <param name="contexts">Opens the database.</param>
    public PriceHistory(IDbContextFactory<StorageContext> contexts)
    {
        _contexts = contexts;
    }

    internal static ImmutableArray<long> Read(string lots)
    {
        return [.. lots.Split(',').Select(lot => long.Parse(lot, CultureInfo.InvariantCulture))];
    }

    /// <summary>Reads an item's history on a server.</summary>
    /// <param name="serverId">The server.</param>
    /// <param name="itemId">The item.</param>
    /// <param name="cancellationToken">Stops the read.</param>
    /// <returns>When, by the computer's clock and to the hour, and the lowest price of a lot of each size, 0 for a size nobody sold; the oldest first.</returns>
    public async Task<IReadOnlyList<(DateTime At, ImmutableArray<long> Lots)>> OfAsync(int serverId, int itemId, CancellationToken cancellationToken = default)
    {
        var context = await _contexts.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        await using (context.ConfigureAwait(false))
        {
            var kept = await context.MarketReadings.AsNoTracking().Where(reading => reading.ServerId == serverId && reading.ItemId == itemId).ToListAsync(cancellationToken).ConfigureAwait(false);

            return [.. kept.OrderBy(reading => reading.Day).ThenBy(reading => reading.Hour).Select(reading => (reading.Day.ToDateTime(new TimeOnly(reading.Hour, 0)), Read(reading.Lots)))];
        }
    }
}
