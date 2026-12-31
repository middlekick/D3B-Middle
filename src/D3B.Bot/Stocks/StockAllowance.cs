using D3B.Bot.Runtime;

namespace D3B.Bot.Stocks;

/// <summary>What an activity that also gets items may use up of them: never what the rules held back as it began (D750).</summary>
/// <remarks>What it gets itself is its own. Else an activity short of an item to be kept would buy until the whole of it was.</remarks>
public sealed class StockAllowance
{
    private readonly StockUse _use;
    private readonly Dictionary<int, long> _held = [];
    private (int Version, DateTimeOffset? Bank) _read = (-1, null);

    /// <summary>Initializes a new instance of the <see cref="StockAllowance"/> class.</summary>
    /// <param name="use">What the activity uses the items for.</param>
    public StockAllowance(StockUse use)
    {
        _use = use;
    }

    /// <summary>Tells how many of an item may be used, of those within reach.</summary>
    /// <param name="context">The activity's context.</param>
    /// <param name="itemId">The item.</param>
    /// <param name="reached">How many are within reach.</param>
    /// <returns>How many.</returns>
    public int Of(BotContext context, int itemId, int reached)
    {
        ArgumentNullException.ThrowIfNull(context);

        var guard = context.Guard;

        if (guard.Rules.IsEmpty)
            return reached;

        // A bank just seen tells of what was there already, which the activity did not get.
        var read = (guard.Version, guard.BankSeenAt(context.State));

        if (_read != read)
        {
            _held.Clear();
            _read = read;
        }

        var spare = context.SpareOf(itemId, _use);

        if (spare is long.MaxValue)
            return reached;

        if (guard.IsProtected(context.State, itemId))
            return 0;

        var owned = guard.Owned(context.State, itemId);

        if (!_held.TryGetValue(itemId, out var held))
            _held[itemId] = held = owned - spare;

        return (int)Math.Clamp(owned - held, 0, reached);
    }
}
