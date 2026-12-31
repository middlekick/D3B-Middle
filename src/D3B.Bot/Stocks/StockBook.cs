using System.Collections.Frozen;
using System.Collections.Immutable;
using D3B.Bot.Characters;

namespace D3B.Bot.Stocks;

/// <summary>What every character owns, where, and when it was last seen: one per host (D746, D747).</summary>
/// <remarks>
/// A place no one opened yet is not in it: it is unknown, which is not empty. Read from any thread, whole: each change makes
/// new collections.
/// </remarks>
public sealed class StockBook
{
    private readonly Lock _gate = new();
    private Snapshot _now = new(ImmutableDictionary<StockKey, KnownStock>.Empty, ImmutableDictionary<(long, int), KnownLot>.Empty, 0);

    /// <summary>Gets what each place held.</summary>
    public ImmutableDictionary<StockKey, KnownStock> Stocks => Volatile.Read(ref _now).Stocks;

    /// <summary>Gets the lots on sale, by account and id.</summary>
    public ImmutableDictionary<(long AccountId, int Uid), KnownLot> Lots => Volatile.Read(ref _now).Lots;

    /// <summary>Gets a number each change raises.</summary>
    public int Version => Volatile.Read(ref _now).Version;

    /// <summary>Takes back what the database kept, before any bot plays.</summary>
    /// <param name="stocks">The places.</param>
    /// <param name="lots">The lots.</param>
    public void Remember(IEnumerable<KnownStock> stocks, IEnumerable<KnownLot> lots)
    {
        Change(now => now with
        {
            Stocks = stocks.ToImmutableDictionary(stock => stock.Key).SetItems(now.Stocks),
            Lots = lots.ToImmutableDictionary(lot => (lot.AccountId, lot.Uid)).SetItems(now.Lots),
        });
    }

    /// <summary>Notes what a character carries and wears.</summary>
    /// <param name="state">The character.</param>
    /// <param name="at">When.</param>
    public void Carry(CharacterState state, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(state);

        var stacks = state.Inventory.Values.ToLookup(stack => stack.IsWorn);

        foreach (var worn in new[] { false, true })
        {
            var items = stacks[worn].GroupBy(stack => stack.ItemId).ToFrozenDictionary(group => group.Key, group => group.Sum(stack => (long)stack.Quantity));

            Hold(new KnownStock(new StockKey(worn ? StockPlace.Worn : StockPlace.Bags, state.Key.AccountId, state.ServerId, state.Key.CharacterId), items, worn ? 0 : state.Kamas, at));
        }
    }

    /// <summary>Notes what a place holds; its kamas, when not said, stay those known.</summary>
    /// <param name="stock">What it holds.</param>
    public void Hold(KnownStock stock)
    {
        ArgumentNullException.ThrowIfNull(stock);

        Change(now => now with { Stocks = now.Stocks.SetItem(stock.Key, stock with { Kamas = stock.Kamas ?? now.Stocks.GetValueOrDefault(stock.Key)?.Kamas }) });
    }

    /// <summary>Adds kamas to a place whose kamas are known: a sale pays the bank, whoever is away.</summary>
    /// <param name="key">The place.</param>
    /// <param name="kamas">How many.</param>
    public void Pay(StockKey key, long kamas)
    {
        Change(now => now.Stocks.TryGetValue(key, out var stock) && stock.Kamas is { } held ? now with { Stocks = now.Stocks.SetItem(key, stock with { Kamas = held + kamas }) } : now);
    }

    /// <summary>Notes every lot an account has in a house, as it opens to sell.</summary>
    /// <param name="accountId">The account.</param>
    /// <param name="houseId">The house.</param>
    /// <param name="lots">Its lots; those no longer among them are gone.</param>
    public void List(long accountId, int houseId, IReadOnlyCollection<KnownLot> lots)
    {
        ArgumentNullException.ThrowIfNull(lots);

        Change(now => now with
        {
            Lots = now.Lots.RemoveRange(now.Lots.Values.Where(lot => lot.AccountId == accountId && lot.HouseId == houseId).Select(lot => (lot.AccountId, lot.Uid)))
                .SetItems(lots.Select(lot => KeyValuePair.Create((lot.AccountId, lot.Uid), lot with { ServerId = now.Lots.GetValueOrDefault((lot.AccountId, lot.Uid))?.ServerId ?? lot.ServerId }))),
        });
    }

    /// <summary>Notes a lot put on sale.</summary>
    /// <param name="lot">The lot.</param>
    public void Put(KnownLot lot)
    {
        ArgumentNullException.ThrowIfNull(lot);

        Change(now => now with { Lots = now.Lots.SetItem((lot.AccountId, lot.Uid), lot) });
    }

    /// <summary>Notes a lot no longer on sale.</summary>
    /// <param name="accountId">The account.</param>
    /// <param name="uid">The lot.</param>
    /// <returns>The lot, or <see langword="null"/> when it was not known.</returns>
    public KnownLot? Take(long accountId, int uid)
    {
        var lot = Lots.GetValueOrDefault((accountId, uid));

        if (lot is not null)
            Change(now => now with { Lots = now.Lots.Remove((accountId, uid)) });

        return lot;
    }

    private void Change(Func<Snapshot, Snapshot> change)
    {
        lock (_gate)
        {
            var changed = change(_now);

            if (!ReferenceEquals(changed, _now))
                Volatile.Write(ref _now, changed with { Version = _now.Version + 1 });
        }
    }

    private sealed record Snapshot(ImmutableDictionary<StockKey, KnownStock> Stocks, ImmutableDictionary<(long AccountId, int Uid), KnownLot> Lots, int Version);
}
