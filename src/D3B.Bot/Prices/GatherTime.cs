using D3B.Bot.Quests;
using D3B.Data;
using D3B.Data.Jobs;

namespace D3B.Bot.Prices;

/// <summary>About how long it takes to get an item oneself (D812).</summary>
public static class GatherTime
{
    /// <summary>Reckons it.</summary>
    /// <param name="tables">The game's tables.</param>
    /// <param name="estimator">What knows which monster drops an item; <see langword="null"/> when the pack holds no map.</param>
    /// <param name="itemId">The item.</param>
    /// <param name="count">How many.</param>
    /// <param name="times">How long a fight takes.</param>
    /// <returns>The time; <see langword="null"/> for an item neither gathered nor dropped, whose time nothing tells.</returns>
    public static QuestSpan? Of(GameTables tables, FarmEstimator? estimator, int itemId, long count, QuestTimes times)
    {
        ArgumentNullException.ThrowIfNull(tables);
        ArgumentNullException.ThrowIfNull(times);

        return Array.Exists(tables.Jobs.Skills.ToArray(), skill => skill.GatheredItemId == itemId && itemId != Skill.NoItem) ? OfHarvest(count) : OfFights(estimator, itemId, count, times);
    }

    /// <summary>Reckons the time of a harvest.</summary>
    /// <param name="count">How many are gathered.</param>
    /// <returns>The time.</returns>
    public static QuestSpan OfHarvest(long count)
    {
        // ponytail: a cut and the way to it, one item to a plant at worst and three at best; the circuits' real laps would replace it.
        return new QuestSpan(TimeSpan.FromSeconds(2.6 * count), TimeSpan.FromSeconds(4 * count), TimeSpan.FromSeconds(7.8 * count));
    }

    /// <summary>Reckons the time of the fights an item is dropped in.</summary>
    /// <param name="estimator">What knows which monster drops an item; <see langword="null"/> when the pack holds no map.</param>
    /// <param name="itemId">The item.</param>
    /// <param name="count">How many.</param>
    /// <param name="times">How long a fight takes.</param>
    /// <returns>The time; <see langword="null"/> for an item no usual monster drops.</returns>
    public static QuestSpan? OfFights(FarmEstimator? estimator, int itemId, long count, QuestTimes times)
    {
        ArgumentNullException.ThrowIfNull(times);

        if (estimator?.BestDropOf(itemId) is not { } drop)
            return null;

        // ponytail: a group holds one to four of the monster; the fights counted by zone would replace it.
        var beaten = count / (drop.Chance / 100);
        var fight = times.Of(QuestStepKind.Fight);

        return new QuestSpan(fight.Least * (beaten / 4), fight.Usual * (beaten / 2), fight.Most * beaten);
    }
}
