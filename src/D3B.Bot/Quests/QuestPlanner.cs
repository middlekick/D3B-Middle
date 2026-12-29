using System.Collections.Concurrent;
using System.Collections.Frozen;
using D3B.Bot.Characters;
using D3B.Data.Quests;
using D3B.Data.World;
using D3B.Engine.Criteria;

namespace D3B.Bot.Quests;

/// <summary>What the client's tables say of doing a quest: how much of it the bot does, where its people and its monsters are (D645).</summary>
public sealed class QuestPlanner
{
    private readonly QuestCatalog _quests;
    private readonly FrozenSet<int> _onNotices;
    private readonly FrozenDictionary<int, int[]> _lairs;
    private readonly FrozenDictionary<(int X, int Y), long[]> _places;
    private readonly FrozenDictionary<int, (int QuestId, int Index)> _objectives;
    private readonly ConcurrentDictionary<int, Criterion> _criteria = new();

    /// <summary>Initializes a new instance of the <see cref="QuestPlanner"/> class.</summary>
    /// <param name="quests">The pack's quests.</param>
    /// <param name="atlas">The pack's atlas.</param>
    /// <param name="notices">The notices of the militias' boards; null, those measured.</param>
    public QuestPlanner(QuestCatalog quests, WorldAtlas atlas, IReadOnlyList<WantedNotice>? notices = null)
    {
        ArgumentNullException.ThrowIfNull(quests);
        ArgumentNullException.ThrowIfNull(atlas);

        _quests = quests;
        _onNotices = (notices ?? WantedNotice.Measured).Select(notice => notice.QuestId).ToFrozenSet();

        var positions = atlas.Positions.ToArray();

        // A sub-area with no map on a world map is a dungeon, which no hunt enters: a boss lives nowhere a quest's hunt goes.
        var open = positions.Where(position => position.WorldMap >= 0).Select(position => position.SubAreaId).ToHashSet();

        _lairs = atlas.SubAreas.ToArray()
            .Where(subArea => open.Contains(subArea.Id))
            .SelectMany(subArea => atlas.MonstersOf(subArea).ToArray().Select(monster => (Monster: monster, SubArea: subArea.Id)))
            .GroupBy(lair => lair.Monster, lair => lair.SubArea)
            .ToFrozenDictionary(lairs => lairs.Key, lairs => lairs.Distinct().ToArray());
        _objectives = quests.Quests.ToArray()
            .SelectMany(quest => quests.ObjectivesOf(quest).ToArray().Select((objective, index) => (objective.Id, Place: (quest.Id, index))))
            .DistinctBy(objective => objective.Id)
            .ToFrozenDictionary(objective => objective.Id, objective => objective.Place);
        _places = positions.GroupBy(position => ((int)position.X, (int)position.Y), position => position.MapId).ToFrozenDictionary(maps => maps.Key, maps => maps.ToArray());
    }

    /// <summary>Gets the monster an objective asks to beat.</summary>
    /// <param name="quest">The quest.</param>
    /// <param name="objective">One of its objectives.</param>
    /// <returns>The monster; 0 when the objective asks for none. A notice's first objective is a text, whose monster the pack names (D643).</returns>
    public static int PreyOf(in Quest quest, in QuestObjective objective)
    {
        return objective.IsFight ? objective.Target : quest.WantedMonsterId > 0 && objective.Kind is QuestObjectiveKind.Free && objective.MapId is 0 ? quest.WantedMonsterId : 0;
    }

    /// <summary>Gets what a quest asks of who starts it.</summary>
    /// <param name="quest">The quest.</param>
    /// <returns>Its criterion, parsed once.</returns>
    public Criterion CriterionOf(in Quest quest)
    {
        return _criteria.GetOrAdd(quest.Id, id => Criterion.Parse(_quests.CriterionOf(id)));
    }

    /// <summary>Tells whether a quest asks for another one, done or under way: those that do not come first (D648).</summary>
    /// <param name="quest">The quest.</param>
    /// <returns>Whether it does.</returns>
    public bool AsksForAnother(in Quest quest)
    {
        var text = _quests.CriterionOf(quest.Id);

        return text.Contains("Qf=", StringComparison.Ordinal) || text.Contains("Qa=", StringComparison.Ordinal) || text.Contains("QF>", StringComparison.Ordinal);
    }

    /// <summary>Tells whether a quest opens while another one is under way.</summary>
    /// <param name="quest">The quest.</param>
    /// <param name="other">The other one.</param>
    /// <returns>Whether its criterion asks for the other under way.</returns>
    public bool IsOpenedBy(in Quest quest, in Quest other)
    {
        return _quests.CriterionOf(quest.Id).Split('&', '|', '(', ')').Contains($"Qa={other.Id}");
    }

    /// <summary>Gets the quest an objective is of.</summary>
    /// <param name="objectiveId">The objective.</param>
    /// <returns>The quest's id; null when no quest of the pack has it.</returns>
    public int? QuestOf(int objectiveId)
    {
        return _objectives.TryGetValue(objectiveId, out var place) ? place.QuestId : null;
    }

    /// <summary>Tells where a character is with an objective (D648).</summary>
    /// <param name="state">The character.</param>
    /// <param name="objectiveId">The objective.</param>
    /// <returns>Below 0 before it, 0 while it is to be met, above 0 once past it; null when the server has not said.</returns>
    public int? ProgressOf(CharacterState state, int objectiveId)
    {
        ArgumentNullException.ThrowIfNull(state);

        if (!_objectives.TryGetValue(objectiveId, out var place))
            return null;

        if (!state.Quests.TryGetValue(place.QuestId, out var progress))
            return state.FinishedQuests.Contains(place.QuestId) ? 1 : -1;

        if (progress.Objectives.IsEmpty)
            return null;

        // The server shows a step's objectives as they come: one not shown yet is after those it shows.
        return progress.Objectives.Contains(objectiveId) ? 0
            : place.Index < progress.Objectives.Max(id => _objectives.TryGetValue(id, out var shown) ? shown.Index : 0) ? 1
            : -1;
    }

    /// <summary>Gets the sub-areas a monster lives in, dungeons aside.</summary>
    /// <param name="monsterId">The monster.</param>
    /// <returns>The sub-areas' ids; empty when it lives in none.</returns>
    public IReadOnlyList<int> LairsOf(int monsterId)
    {
        return _lairs.TryGetValue(monsterId, out var lairs) ? lairs : [];
    }

    /// <summary>Gets the maps an objective may be met on, by the surest first.</summary>
    /// <param name="quest">The quest.</param>
    /// <param name="objective">One of its objectives.</param>
    /// <param name="day">The day, whose season chooses the temple's hall for the Almanax (D646).</param>
    /// <returns>The sets of maps to look in, one after the other: the objective's own, those its NPC is known on, then those at its coordinates.</returns>
    public IReadOnlyList<IReadOnlySet<long>> PlacesOf(in Quest quest, in QuestObjective objective, DateTimeOffset day)
    {
        var places = new List<IReadOnlySet<long>>();

        if (objective.MapId > 0)
            places.Add(new HashSet<long> { objective.MapId });

        if (objective.IsTalk && _quests.MapsOfNpc(objective.Target) is { Count: > 0 } known)
            places.Add(known.ToHashSet());

        if (quest.CategoryId is QuestCategory.Almanax && places.Count is 0)
            places.Add(AlmanaxTemple.HallsOf(day));

        if (objective.X is not QuestObjective.NoCoordinate && _places.TryGetValue((objective.X, objective.Y), out var there))
            places.Add(there.ToHashSet());

        return places;
    }

    /// <summary>Tells how much of a quest the bot does by itself.</summary>
    /// <param name="quest">The quest.</param>
    /// <returns>The least of its objectives'; manual too for a dungeon's quest, and for one that nothing the bot knows of starts.</returns>
    public QuestAutomation AutomationOf(in Quest quest)
    {
        if (quest.IsDungeon || quest.ObjectiveCount is 0 || !StartsByItself(quest))
            return QuestAutomation.Manual;

        var least = QuestAutomation.Automatic;

        foreach (var objective in _quests.ObjectivesOf(quest))
        {
            var automation = AutomationOf(quest, objective);

            if (automation < least)
                least = automation;
        }

        return least;
    }

    /// <summary>Tells how much of an objective the bot does by itself.</summary>
    /// <param name="quest">The quest.</param>
    /// <param name="objective">One of its objectives.</param>
    /// <returns>How much.</returns>
    public QuestAutomation AutomationOf(in Quest quest, in QuestObjective objective)
    {
        if (PreyOf(quest, objective) is > 0 and var prey)
            return LairsOf(prey).Count > 0 ? QuestAutomation.Automatic : QuestAutomation.Manual;

        var placed = PlacesOf(quest, objective, default).Count > 0;

        return objective.Kind switch
        {
            QuestObjectiveKind.See or QuestObjectiveKind.Show or QuestObjectiveKind.Bring or QuestObjectiveKind.Return => placed ? QuestAutomation.Automatic : QuestAutomation.Manual,
            QuestObjectiveKind.DiscoverMap => objective.MapId > 0 ? QuestAutomation.Automatic : QuestAutomation.Manual,
            QuestObjectiveKind.DiscoverSubArea => QuestAutomation.Automatic,
            QuestObjectiveKind.Free or QuestObjectiveKind.Escort => placed ? QuestAutomation.Partial : QuestAutomation.Manual,
            _ => QuestAutomation.Manual,
        };
    }

    private bool StartsByItself(in Quest quest)
    {
        if (_onNotices.Contains(quest.Id))
            return true;

        foreach (var start in _quests.StartsOf(quest))
        {
            if (start is { NpcId: > 0, MapId: > 0 })
                return true;
        }

        return false;
    }
}
