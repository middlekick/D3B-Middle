using D3B.App.Localization;
using D3B.Data;
using D3B.Data.Quests;
using D3B.Data.Texts;
using D3B.Data.World;

namespace D3B.App.ViewModels.Quests;

/// <summary>The quests in the player's words: the names, and what each step asks for (D648, D810).</summary>
internal sealed class QuestWords
{
    private readonly Localizer _localizer;
    private readonly GameTables _tables;
    private readonly GameTexts? _texts;
    private readonly GameWorld? _world;

    /// <summary>Initializes a new instance of the <see cref="QuestWords"/> class.</summary>
    /// <param name="localizer">The app's texts.</param>
    /// <param name="tables">The game's tables.</param>
    /// <param name="texts">The game's texts, when the pack holds them.</param>
    /// <param name="world">The world, when the pack holds it.</param>
    public QuestWords(Localizer localizer, GameTables tables, GameTexts? texts, GameWorld? world)
    {
        _localizer = localizer;
        _tables = tables;
        _texts = texts;
        _world = world;
    }

    /// <summary>Names a quest.</summary>
    /// <param name="id">The quest.</param>
    /// <returns>Its name.</returns>
    public string Quest(int id)
    {
        return _tables.Quests.TryGetQuest(id, out var quest) ? Name(quest.NameId, id) : $"#{id}";
    }

    /// <summary>Names a monster.</summary>
    /// <param name="id">The monster.</param>
    /// <returns>Its name.</returns>
    public string Monster(int id)
    {
        return _tables.Monsters.TryGetMonster(id, out var monster) ? Name(monster.NameId, id) : $"#{id}";
    }

    /// <summary>Names an item.</summary>
    /// <param name="id">The item.</param>
    /// <returns>Its name.</returns>
    public string Item(int id)
    {
        return _tables.Items.TryGetItem(id, out var item) ? Name(item.NameId, id) : $"#{id}";
    }

    /// <summary>Names an NPC.</summary>
    /// <param name="id">The NPC.</param>
    /// <returns>Its name.</returns>
    public string Npc(int id)
    {
        return _tables.Npcs.TryGetNpc(id, out var npc) ? Name(npc.NameId, id) : $"#{id}";
    }

    /// <summary>Names a sub-area.</summary>
    /// <param name="id">The sub-area.</param>
    /// <returns>Its name.</returns>
    public string SubArea(int id)
    {
        return _world is not null && _world.Atlas.TryGetSubArea(id, out var subArea) ? Name(subArea.NameId, id) : $"#{id}";
    }

    /// <summary>Says what an objective asks for: the game's own words when it is a text, a sentence of its kind else.</summary>
    /// <param name="objective">The objective.</param>
    /// <returns>It.</returns>
    public string Step(in QuestObjective objective)
    {
        return objective.Kind switch
        {
            QuestObjectiveKind.Free or QuestObjectiveKind.DiscoverMap => Name(objective.Target, objective.Id),
            QuestObjectiveKind.See or QuestObjectiveKind.Return => _localizer.Format($"QuestStep{objective.Kind}", Npc(objective.Target)),
            QuestObjectiveKind.Show or QuestObjectiveKind.Bring => _localizer.Format($"QuestStep{objective.Kind}", Npc(objective.Target), objective.Count, Item(objective.Detail)),
            QuestObjectiveKind.BringSouls => _localizer.Format("QuestStepBringSouls", Npc(objective.Target), Math.Max(1, objective.Count), Monster(objective.Detail)),
            QuestObjectiveKind.Escort => _localizer["QuestStepEscort"],
            QuestObjectiveKind.DiscoverSubArea => _localizer.Format("QuestStepDiscoverSubArea", SubArea(objective.Target)),
            QuestObjectiveKind.Beat or QuestObjectiveKind.BeatAtOnce or QuestObjectiveKind.BeatOnMap => _localizer.Format("QuestStepBeat", Math.Max(1, objective.Detail), Monster(objective.Target)),
            QuestObjectiveKind.Craft => _localizer.Format("QuestStepCraft", Item(objective.Target)),
            _ => _localizer["QuestStepOther"],
        };
    }

    private string Name(int nameId, int id)
    {
        return _texts is not null && _texts.TryGet(_localizer.GameLanguage, nameId, out var name) ? name : $"#{id}";
    }
}
