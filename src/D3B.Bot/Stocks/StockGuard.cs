using System.Collections.Immutable;
using D3B.Bot.Characters;

namespace D3B.Bot.Stocks;

/// <summary>Tells how many of an item may leave: the one keeper every sale, gift, craft and quest asks (D750).</summary>
/// <remarks>
/// The order never changes: what is protected never leaves, what is reserved goes to its use, the first reservation first, what is
/// to be kept stays, and only the rest is free. It counts what the character carries and every place known on its server, the
/// guild's chest, the equipment and the lots on sale aside; a place not seen for a week counts for nothing, so that more is kept.
/// </remarks>
public sealed class StockGuard
{
    /// <summary>How long what a place held is trusted.</summary>
    public static readonly TimeSpan Trusted = TimeSpan.FromDays(7);

    private readonly StockBook _book;
    private readonly Func<int, int> _typeOf;
    private readonly TimeProvider _time;
    private Snapshot _now = new([], 0);

    /// <summary>Gets the rules, the first served first.</summary>
    public ImmutableArray<StockRule> Rules => Volatile.Read(ref _now).Rules;

    /// <summary>Gets a number each change raises.</summary>
    public int Version => Volatile.Read(ref _now).Version;

    /// <summary>Initializes a new instance of the <see cref="StockGuard"/> class.</summary>
    /// <param name="book">What each place holds.</param>
    /// <param name="typeOf">Gives an item's type, 0 for an unknown one.</param>
    /// <param name="time">The clock.</param>
    public StockGuard(StockBook book, Func<int, int> typeOf, TimeProvider time)
    {
        _book = book;
        _typeOf = typeOf;
        _time = time;
    }

    /// <summary>Holds the rules given, in place of those held.</summary>
    /// <param name="rules">The rules.</param>
    public void Use(IEnumerable<StockRule> rules)
    {
        ArgumentNullException.ThrowIfNull(rules);

        Volatile.Write(ref _now, new Snapshot([.. rules.OrderBy(rule => rule.Id)], _now.Version + 1));
    }

    /// <summary>Tells whether an item never leaves a character.</summary>
    /// <param name="state">The character.</param>
    /// <param name="itemId">The item.</param>
    /// <returns>Whether it is protected.</returns>
    public bool IsProtected(CharacterState state, int itemId)
    {
        ArgumentNullException.ThrowIfNull(state);

        return Of(state, itemId).Any(rule => rule.Kind is StockRuleKind.Protect);
    }

    /// <summary>Tells when a character's bank was last seen.</summary>
    /// <param name="state">The character.</param>
    /// <returns>When; <see langword="null"/> if never.</returns>
    public DateTimeOffset? BankSeenAt(CharacterState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        return _book.Stocks.GetValueOrDefault(new StockKey(StockPlace.Bank, state.Key.AccountId, state.ServerId))?.At;
    }

    /// <summary>Counts what a character's server holds of an item, that could leave.</summary>
    /// <param name="state">The character.</param>
    /// <param name="itemId">The item.</param>
    /// <returns>How many.</returns>
    public long Owned(CharacterState state, int itemId)
    {
        ArgumentNullException.ThrowIfNull(state);

        var since = _time.GetUtcNow() - Trusted;

        return state.Inventory.Values.Where(stack => stack.ItemId == itemId && !stack.IsWorn).Sum(stack => (long)stack.Quantity)
            + _book.Stocks.Values
                .Where(stock => stock.Key.ServerId == state.ServerId && stock.At >= since && stock.Key.Place switch
                {
                    StockPlace.Bags => stock.Key.CharacterId != state.Key.CharacterId,
                    StockPlace.Bank or StockPlace.HavenBag => true,
                    _ => false,
                })
                .Sum(stock => stock.Items.GetValueOrDefault(itemId));
    }

    /// <summary>Tells how many of an item may leave a character for a use.</summary>
    /// <param name="state">The character.</param>
    /// <param name="itemId">The item.</param>
    /// <param name="use">What for.</param>
    /// <param name="profile">The profile that asks, if any.</param>
    /// <returns>How many; <see cref="long.MaxValue"/> when no rule names it.</returns>
    public long Spare(CharacterState state, int itemId, StockUse use, string? profile)
    {
        ArgumentNullException.ThrowIfNull(state);

        var rules = Of(state, itemId).ToList();

        if (rules.Count is 0)
            return long.MaxValue;

        if (rules.Exists(rule => rule.Kind is StockRuleKind.Protect))
            return 0;

        var left = Owned(state, itemId);
        var own = 0L;

        foreach (var rule in rules.Where(rule => rule.Kind is StockRuleKind.Reserve))
        {
            var taken = Math.Min(left, rule.Quantity);

            left -= taken;

            if (rule.Serves(use, profile))
                own += taken;
        }

        return own + Math.Max(0, left - rules.Where(rule => rule.Kind is StockRuleKind.Keep).Select(rule => rule.Quantity).DefaultIfEmpty().Max());
    }

    private IEnumerable<StockRule> Of(CharacterState state, int itemId)
    {
        return Rules.Where(rule => (rule.ServerId is 0 || rule.ServerId == state.ServerId)
            && (rule.CharacterId is 0 || rule.CharacterId == state.Key.CharacterId)
            && (rule.ItemId == itemId || (rule.TypeId is not 0 && rule.TypeId == _typeOf(itemId))));
    }

    private sealed record Snapshot(ImmutableArray<StockRule> Rules, int Version);
}
