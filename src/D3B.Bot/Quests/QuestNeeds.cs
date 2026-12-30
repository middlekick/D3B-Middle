using D3B.Bot.Characters;
using D3B.Data;
using D3B.Data.Items;
using D3B.Data.Quests;

namespace D3B.Bot.Quests;

/// <summary>Adds up what quests ask for, to have it before they start (D686).</summary>
public static class QuestNeeds
{
    /// <summary>Lists the items quests ask to bring, to show or to craft with.</summary>
    /// <remarks>What only a quest gives, its own items, is found on the way and cannot be bought: it is left out.</remarks>
    /// <param name="tables">The game's tables.</param>
    /// <param name="planner">What knows how far a character is.</param>
    /// <param name="quests">The quests.</param>
    /// <param name="state">The character, whose steps done ask for nothing more; <see langword="null"/> for none.</param>
    /// <returns>The items, in the order the quests ask for them.</returns>
    public static IReadOnlyList<QuestNeed> Of(GameTables tables, QuestPlanner planner, IEnumerable<int> quests, CharacterState? state)
    {
        ArgumentNullException.ThrowIfNull(tables);
        ArgumentNullException.ThrowIfNull(planner);
        ArgumentNullException.ThrowIfNull(quests);

        var needs = new Dictionary<int, QuestNeed>();

        foreach (var id in quests.Distinct())
        {
            if (!tables.Quests.TryGetQuest(id, out var quest))
                continue;

            foreach (var (item, count) in OfOne(tables, planner, quest, state))
            {
                if (!tables.Items.TryGetItem(item, out var found) || !tables.Items.TryGetType(found.TypeId, out var type) || type.CategoryId is not ((int)ItemCategory.Equipment or (int)ItemCategory.Consumable or (int)ItemCategory.Resource))
                    continue;

                needs[item] = needs.TryGetValue(item, out var need) ? need with { Count = need.Count + count, Quests = need.Quests.Add(id) } : new QuestNeed(item, count, [id]);
            }
        }

        return [.. needs.Values];
    }

    private static Dictionary<int, int> OfOne(GameTables tables, QuestPlanner planner, in Quest quest, CharacterState? state)
    {
        var brought = new Dictionary<int, int>();
        var shown = new Dictionary<int, int>();
        var crafted = new HashSet<int>();

        foreach (var objective in tables.Quests.ObjectivesOf(quest))
        {
            if (state is not null && planner.ProgressOf(state, objective.Id) > 0)
                continue;

            if (objective.Kind is QuestObjectiveKind.Bring)
                brought[objective.Detail] = brought.GetValueOrDefault(objective.Detail) + Math.Max(1, objective.Count);
            else if (objective.Kind is QuestObjectiveKind.Show)
                shown[objective.Detail] = Math.Max(shown.GetValueOrDefault(objective.Detail), objective.Count);
            else if (objective.Kind is QuestObjectiveKind.Craft)
                crafted.Add(objective.Target);
        }

        // An item shown stays with the player, who may bring it next.
        foreach (var (item, count) in shown)
            brought[item] = Math.Max(brought.GetValueOrDefault(item), Math.Max(1, count));

        // Crafted for the quest, it takes its ingredients rather than itself.
        foreach (var item in crafted)
        {
            var count = Math.Max(1, brought.GetValueOrDefault(item));

            brought.Remove(item);

            foreach (var line in tables.Recipes.LinesOf(item))
                brought[line.IngredientId] = brought.GetValueOrDefault(line.IngredientId) + (line.Quantity * count);
        }

        return brought;
    }
}
