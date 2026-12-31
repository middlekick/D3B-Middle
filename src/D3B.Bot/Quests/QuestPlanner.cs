using System.Collections.Concurrent;
using System.Collections.Frozen;
using D3B.Bot.Characters;
using D3B.Data.Dungeons;
using D3B.Data.Quests;
using D3B.Data.World;
using D3B.Engine.Criteria;

namespace D3B.Bot.Quests;

/// <summary>What the client's tables say of doing a quest: how much of it the bot does, where its people and its monsters are (D645).</summary>
public sealed class QuestPlanner
{
    private const int MostRooms = 25;

    // More maps than this for a step's other objective say little of where one the game places nowhere is met.
    private const int MostNear = 6;

    // Measured on 66 pages: the place of 24 objectives in 25 is among the first three positions of its lead.
    private const int MostOthers = 4;

    private readonly QuestCatalog _quests;
    private readonly QuestBook _book;
    private readonly DungeonCatalog? _dungeonCatalog;
    private readonly FrozenDictionary<long, (int X, int Y, int SubAreaId)> _positions;
    private readonly FrozenDictionary<int, int> _dungeons;
    private readonly FrozenDictionary<int, int[]> _lairs;
    private readonly FrozenDictionary<(int X, int Y), long[]> _places;
    private readonly FrozenSet<long> _outdoors;
    private readonly FrozenDictionary<int, (int QuestId, int Index)> _objectives;
    private readonly ConcurrentDictionary<int, Criterion> _criteria = new();

    /// <summary>Gets whether the guide's page is counted on for what the game's tables do not place (D663).</summary>
    public bool UsesGuide { get; init; } = true;

    /// <summary>Initializes a new instance of the <see cref="QuestPlanner"/> class.</summary>
    /// <param name="quests">The pack's quests.</param>
    /// <param name="atlas">The pack's atlas.</param>
    /// <param name="book">What was learned of quests; null, the notices measured alone.</param>
    /// <param name="dungeons">The pack's dungeons, where the monsters of no open sub-area are; null for none.</param>
    public QuestPlanner(QuestCatalog quests, WorldAtlas atlas, QuestBook? book = null, DungeonCatalog? dungeons = null)
    {
        ArgumentNullException.ThrowIfNull(quests);
        ArgumentNullException.ThrowIfNull(atlas);

        _quests = quests;
        _book = book ?? new QuestBook();
        _dungeons = dungeons is null ? FrozenDictionary<int, int>.Empty : Inhabitants(dungeons, atlas);

        var positions = atlas.Positions.ToArray();

        // A sub-area with no map on a world map is a dungeon, which no hunt enters: a boss lives nowhere a quest's hunt goes.
        // Some dungeons' sub-areas show their door's map on the world's: the haunted house for one, whose Boostache was hunted around it (D679).
        var open = positions.Where(position => position.WorldMap >= 0).Select(position => position.SubAreaId).ToHashSet();

        if (dungeons is not null)
            open.ExceptWith(dungeons.SubAreas.ToArray());

        _dungeonCatalog = dungeons;
        _positions = positions.DistinctBy(position => position.MapId).ToFrozenDictionary(position => position.MapId, position => ((int)position.X, (int)position.Y, position.SubAreaId));

        _lairs = atlas.SubAreas.ToArray()
            .Where(subArea => open.Contains(subArea.Id))
            .SelectMany(subArea => atlas.MonstersOf(subArea).ToArray().Select(monster => (Monster: monster, SubArea: subArea.Id)))
            .GroupBy(lair => lair.Monster, lair => lair.SubArea)
            .ToFrozenDictionary(lairs => lairs.Key, lairs => lairs.Distinct().ToArray());
        _outdoors = positions.Where(position => position.WorldMap >= 0).Select(position => position.MapId).ToFrozenSet();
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

    /// <summary>Gets the dungeon a monster is met in, the easiest of several (D663).</summary>
    /// <param name="monsterId">The monster.</param>
    /// <returns>The dungeon's id; null when none holds it.</returns>
    public int? DungeonOf(int monsterId)
    {
        return _dungeons.TryGetValue(monsterId, out var dungeon) ? dungeon : null;
    }

    /// <summary>Gets the dungeon a map is of, so that it is gone through to come there (D679).</summary>
    /// <param name="mapId">The map.</param>
    /// <returns>The dungeon's id; null when the map is no dungeon's.</returns>
    public int? DungeonAt(long mapId)
    {
        if (_dungeonCatalog is null)
            return null;

        if (_dungeonCatalog.TryGetDungeonOfRoom(mapId, out var dungeon))
            return dungeon.Id;

        if (!_positions.TryGetValue(mapId, out var position))
            return null;

        foreach (var other in _dungeonCatalog.Dungeons.Span)
        {
            if (_dungeonCatalog.SubAreasOf(other).Contains(position.SubAreaId))
                return other.Id;
        }

        return null;
    }

    /// <summary>Gets where a map is on the world map.</summary>
    /// <param name="mapId">The map.</param>
    /// <returns>Its position; null when nowhere.</returns>
    public (int X, int Y)? PositionOf(long mapId)
    {
        return _positions.TryGetValue(mapId, out var position) ? (position.X, position.Y) : null;
    }

    /// <summary>Gets the sub-areas around where a lead takes: those of its positions' maps under the sky, and of an objective's own map (D677).</summary>
    /// <param name="lead">The lead.</param>
    /// <param name="mapId">The objective's map; 0 for none.</param>
    /// <returns>The sub-areas' ids.</returns>
    public IReadOnlySet<int> AreasOf(QuestLead lead, long mapId)
    {
        ArgumentNullException.ThrowIfNull(lead);

        return lead.Places.SelectMany(place => MapsAt(place.X, place.Y)).Where(_outdoors.Contains).Append(mapId)
            .Where(_positions.ContainsKey).Select(map => _positions[map].SubAreaId).ToHashSet();
    }

    /// <summary>Orders the maps a lead takes to: for each of its positions those its NPCs are known on, those under the sky, then its rooms; after them the page's other positions (D677).</summary>
    /// <param name="lead">The lead.</param>
    /// <returns>The sets of maps to look in, one after the other.</returns>
    public (IReadOnlyList<IReadOnlySet<long>> Own, IReadOnlyList<IReadOnlySet<long>> Others) PlacesOf(QuestLead lead)
    {
        ArgumentNullException.ThrowIfNull(lead);

        var known = lead.Npcs.SelectMany(npc => _quests.MapsOfNpc(npc)).ToHashSet();

        IEnumerable<IReadOnlySet<long>> At((int X, int Y) place)
        {
            var there = MapsAt(place.X, place.Y);

            yield return there.Where(known.Contains).ToHashSet();
            yield return there.Where(_outdoors.Contains).ToHashSet();

            // A position many rooms share, as the origin does, leads nowhere in particular.
            if (there.Where(map => !_outdoors.Contains(map)).ToHashSet() is { Count: <= MostRooms } inside)
                yield return inside;
        }

        return ([.. lead.Places.SelectMany(At).Where(maps => maps.Count > 0)], [.. lead.Others.Take(MostOthers).SelectMany(At).Where(maps => maps.Count > 0)]);
    }

    /// <summary>Gets the maps at a position, those of every world map that has it.</summary>
    /// <param name="x">The column.</param>
    /// <param name="y">The row.</param>
    /// <returns>The maps; empty when no map is there.</returns>
    public IReadOnlyList<long> MapsAt(int x, int y)
    {
        return _places.TryGetValue((x, y), out var maps) ? maps : [];
    }

    /// <summary>Orders the maps where a guide's stops lead, the likeliest first (D663).</summary>
    /// <param name="stops">The stops, in the order they are tried.</param>
    /// <returns>For each stop the maps its NPCs are known on, then those under the sky; after them all, the rooms that share their positions.</returns>
    public IReadOnlyList<IReadOnlySet<long>> PlacesOf(IEnumerable<GuideStop> stops)
    {
        ArgumentNullException.ThrowIfNull(stops);

        var places = new List<IReadOnlySet<long>>();
        var rooms = new List<IReadOnlySet<long>>();

        foreach (var stop in stops)
        {
            var there = MapsAt(stop.X, stop.Y);

            places.Add(there.Intersect(stop.Npcs.SelectMany(npc => _quests.MapsOfNpc(npc))).ToHashSet());
            places.Add(there.Where(_outdoors.Contains).ToHashSet());

            // A position many rooms share, as the origin does, leads nowhere in particular.
            if (there.Where(map => !_outdoors.Contains(map)).ToHashSet() is { Count: <= MostRooms } inside)
                rooms.Add(inside);
        }

        return [.. places.Concat(rooms).Where(maps => maps.Count > 0)];
    }

    /// <summary>Finds where the step's other objectives are met, the nearest before first: the last lead for one the game places nowhere (D705).</summary>
    /// <param name="quest">The quest.</param>
    /// <param name="objective">The objective.</param>
    /// <returns>The places, each a few maps at most; none for a map to discover, which is where nothing says.</returns>
    public IReadOnlyList<IReadOnlySet<long>> NearOf(in Quest quest, in QuestObjective objective)
    {
        var near = new List<IReadOnlySet<long>>();

        if (objective.Kind is QuestObjectiveKind.DiscoverMap || quest.CategoryId is QuestCategory.Almanax or QuestCategory.Wanted)
            return near;

        var id = objective.Id;
        var stepId = objective.StepId;
        var siblings = _quests.ObjectivesOf(quest).ToArray();
        var rank = Array.FindIndex(siblings, sibling => sibling.Id == id);

        foreach (var sibling in siblings.Index().Where(sibling => sibling.Item.StepId == stepId && sibling.Item.Id != id).OrderBy(sibling => sibling.Index > rank).ThenBy(sibling => Math.Abs(sibling.Index - rank)).Select(sibling => sibling.Item))
        {
            if (PreyOf(quest, sibling) <= 0 && PlacesOf(quest, sibling, default) is [{ Count: <= MostNear } place, ..] && !near.Exists(known => known.SetEquals(place)))
                near.Add(place);
        }

        return near;
    }

    /// <summary>Gets the maps an objective may be met on, by the surest first.</summary>
    /// <param name="quest">The quest.</param>
    /// <param name="objective">One of its objectives.</param>
    /// <param name="day">The day, whose season chooses the temple's hall for the Almanax (D646).</param>
    /// <returns>The sets of maps to look in, one after the other: the one it was met on before, the objective's own, those its NPC is known on, then those at its coordinates.</returns>
    public IReadOnlyList<IReadOnlySet<long>> PlacesOf(in Quest quest, in QuestObjective objective, DateTimeOffset day)
    {
        var places = new List<IReadOnlySet<long>>();

        if (_book.LessonOf(objective.Id) is { } lesson)
            places.Add(new HashSet<long> { lesson.MapId });

        if (objective.MapId > 0)
            places.Add(new HashSet<long> { objective.MapId });

        if (objective.IsTalk && _quests.MapsOfNpc(objective.Target) is { Count: > 0 } known)
            places.Add(known.ToHashSet());

        if (quest.CategoryId is QuestCategory.Almanax && places.Count is 0)
            places.Add(AlmanaxTemple.HallsOf(day));

        // The surface before the caves and the houses that share its coordinates (D729).
        if (objective.X is not QuestObjective.NoCoordinate && _places.TryGetValue((objective.X, objective.Y), out var there))
            places.AddRange(there.GroupBy(_outdoors.Contains).OrderByDescending(maps => maps.Key).Select(maps => maps.ToHashSet()));

        return places;
    }

    /// <summary>Tells how much of a quest the bot does by itself.</summary>
    /// <param name="quest">The quest.</param>
    /// <returns>The least of its objectives'; partial at best for one that only the guide says where to start.</returns>
    public QuestAutomation AutomationOf(in Quest quest)
    {
        return AutomationOf(quest, UsesGuide);
    }

    /// <summary>Tells how much of an objective the bot does by itself.</summary>
    /// <param name="quest">The quest.</param>
    /// <param name="objective">One of its objectives.</param>
    /// <returns>How much.</returns>
    public QuestAutomation AutomationOf(in Quest quest, in QuestObjective objective)
    {
        return AutomationOf(quest, objective, UsesGuide);
    }

    /// <summary>Tells whether a quest has a step, or its start, that the guide alone may place (D663).</summary>
    /// <param name="quest">The quest.</param>
    /// <returns>Whether its page is to be read before it is taken.</returns>
    public bool NeedsGuide(in Quest quest)
    {
        return UsesGuide && AutomationOf(quest, false) is QuestAutomation.Manual && AutomationOf(quest, true) is not QuestAutomation.Manual;
    }

    private static FrozenDictionary<int, int> Inhabitants(DungeonCatalog dungeons, WorldAtlas atlas)
    {
        var subAreas = atlas.SubAreas.ToArray().ToDictionary(subArea => subArea.Id);
        var found = new Dictionary<int, int>();

        foreach (var dungeon in dungeons.Dungeons.ToArray().OrderBy(dungeon => dungeon.MinLevel).ThenBy(dungeon => dungeon.Id))
        {
            foreach (var boss in dungeons.BossesOf(dungeon))
                found.TryAdd(boss, dungeon.Id);
        }

        // A boss is its own dungeon's before it is a guest of another's sub-area.
        foreach (var dungeon in dungeons.Dungeons.ToArray().OrderBy(dungeon => dungeon.MinLevel).ThenBy(dungeon => dungeon.Id))
        {
            foreach (var id in dungeons.SubAreasOf(dungeon))
            {
                if (!subAreas.TryGetValue(id, out var subArea))
                    continue;

                foreach (var monster in atlas.MonstersOf(subArea))
                    found.TryAdd(monster, dungeon.Id);
            }
        }

        return found.ToFrozenDictionary();
    }

    private QuestAutomation AutomationOf(in Quest quest, bool usesGuide)
    {
        // A notice's board and the Almanax's temple are the bot's own: no page of the guide opens them.
        var isGuided = usesGuide && quest.CategoryId is not (QuestCategory.Almanax or QuestCategory.Wanted);

        if (quest.ObjectiveCount is 0)
            return QuestAutomation.Manual;

        var least = StartsByItself(quest) ? QuestAutomation.Automatic : isGuided ? QuestAutomation.Partial : QuestAutomation.Manual;

        foreach (var objective in _quests.ObjectivesOf(quest))
        {
            var automation = AutomationOf(quest, objective, isGuided);

            if (automation < least)
                least = automation;
        }

        return least;
    }

    private QuestAutomation AutomationOf(in Quest quest, in QuestObjective objective, bool isGuided)
    {
        if (PreyOf(quest, objective) is > 0 and var prey)
            return LairsOf(prey).Count > 0 ? QuestAutomation.Automatic : isGuided || DungeonOf(prey) is not null || NearOf(quest, objective).Count > 0 ? QuestAutomation.Partial : QuestAutomation.Manual;

        if (objective.Kind is QuestObjectiveKind.DiscoverSubArea || (objective.IsPlaced && _book.LessonOf(objective.Id) is not null))
            return QuestAutomation.Automatic;

        // A craft asks for a profession, its level and its ingredients: the bot tries, and says what lacks (D705).
        if (!objective.IsPlaced)
            return objective.Kind is QuestObjectiveKind.Craft ? QuestAutomation.Partial : QuestAutomation.Manual;

        var isSure = objective.Kind is QuestObjectiveKind.DiscoverMap ? objective.MapId > 0 : objective.IsTalk;

        return PlacesOf(quest, objective, default).Count is 0 ? (isGuided || NearOf(quest, objective).Count > 0 ? QuestAutomation.Partial : QuestAutomation.Manual)
            : isSure ? QuestAutomation.Automatic
            : QuestAutomation.Partial;
    }

    private bool StartsByItself(in Quest quest)
    {
        if (_book.Notices.ContainsKey(quest.Id))
            return true;

        foreach (var start in _quests.StartsOf(quest))
        {
            if (start is { NpcId: > 0, MapId: > 0 })
                return true;
        }

        return false;
    }
}
