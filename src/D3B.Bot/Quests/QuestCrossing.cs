using System.Collections.Immutable;
using D3B.Bot.Characters;
using D3B.Data;

namespace D3B.Bot.Quests;

/// <summary>Something that serves several goals at once (D813).</summary>
/// <param name="Kind">What it is.</param>
/// <param name="Id">The quest, the dungeon or the item.</param>
/// <param name="Count">How many of the item the goals take together; 1 for the others.</param>
/// <param name="Goals">The goals it serves, by their place among those asked about.</param>
public sealed record QuestCrossing(QuestCrossingKind Kind, int Id, int Count, ImmutableArray<int> Goals)
{
    /// <summary>Finds what the ways left of several goals have in common, what serves the most goals first.</summary>
    /// <param name="tables">The game's tables.</param>
    /// <param name="planner">What knows how far a character is.</param>
    /// <param name="paths">The goals' ways.</param>
    /// <param name="state">The character, or <see langword="null"/> for one that did nothing.</param>
    /// <returns>What at least two of them share: a quest counts once, and its items once as well.</returns>
    public static IReadOnlyList<QuestCrossing> Of(GameTables tables, QuestPlanner planner, IReadOnlyList<DofusPath> paths, CharacterState? state)
    {
        ArgumentNullException.ThrowIfNull(paths);

        var left = paths.Select(path => path.QuestsLeft.ToHashSet()).ToList();

        ImmutableArray<int> Served(Func<int, bool> isServed)
        {
            return [.. Enumerable.Range(0, paths.Count).Where(isServed)];
        }

        return
        [
            .. left.SelectMany(quests => quests).Distinct().Select(id => new QuestCrossing(QuestCrossingKind.Quest, id, 1, Served(goal => left[goal].Contains(id))))
                .Concat(paths.SelectMany(path => path.Dungeons).Distinct().Select(id => new QuestCrossing(QuestCrossingKind.Dungeon, id, 1, Served(goal => paths[goal].Dungeons.Contains(id)))))
                .Concat(QuestNeeds.Of(tables, planner, left.SelectMany(quests => quests), state).Select(need => new QuestCrossing(QuestCrossingKind.Item, need.ItemId, need.Count, Served(goal => need.Quests.Any(left[goal].Contains)))))
                .Where(crossing => crossing.Goals.Length > 1)
                .OrderByDescending(crossing => crossing.Goals.Length).ThenBy(crossing => crossing.Kind),
        ];
    }
}
