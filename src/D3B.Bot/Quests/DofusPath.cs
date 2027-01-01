using System.Globalization;
using System.Text.RegularExpressions;
using D3B.Bot.Characters;
using D3B.Data;
using D3B.Data.Achievements;
using D3B.Data.Quests;
using D3B.Engine.Criteria;

namespace D3B.Bot.Quests;

/// <summary>The way to a Dofus for a character, as it stands (D717): the quests in the order to do them, with those they wait for, and what they ask of the character.</summary>
/// <remarks>Nothing is remembered of it: made anew from what the server says is done, it goes on where the character stopped.</remarks>
public sealed partial class DofusPath
{
    // The profession the client files under the recipes anyone may craft.
    private const int NoJob = 1;

    private static readonly CriterionFacts _nothing = new()
    {
        Level = 0,
        Items = new Dictionary<int, int>(),
        FinishedQuests = new HashSet<int>(),
        ActiveQuests = new HashSet<int>(),
        FinishedAchievements = new HashSet<int>(),
        ObjectiveProgress = static _ => -1,
        StartFlag = 1,
    };

    private readonly GameTables _tables;
    private readonly QuestPlanner _planner;
    private readonly CharacterState? _state;
    private readonly CriterionFacts _facts;
    private readonly QuestTimes _times;
    private readonly HashSet<(int First, int Then)> _waits = [];
    private readonly HashSet<QuestStepKind> _kinds = [];
    private readonly HashSet<int> _asked = [];
    private readonly HashSet<int> _walked = [];
    private readonly HashSet<int> _opened = [];
    private readonly List<DofusStep> _steps = [];
    private readonly List<DofusRequirement> _requirements = [];
    private readonly SortedSet<int> _dungeons = [];

    /// <summary>Gets the Dofus.</summary>
    public DofusSource Source { get; }

    /// <summary>Gets the steps, each after those it waits for.</summary>
    public IReadOnlyList<DofusStep> Steps => _steps;

    /// <summary>Gets what the quests left ask of the character besides other quests.</summary>
    public IReadOnlyList<DofusRequirement> Requirements => _requirements;

    /// <summary>Gets the dungeons the quests left go through, by identifier.</summary>
    public IReadOnlyCollection<int> Dungeons => _dungeons;

    /// <summary>Gets the quests left, in the order to do them.</summary>
    public IReadOnlyList<int> QuestsLeft => [.. _steps.Where(step => step is { IsDone: false, QuestId: > 0 }).Select(step => step.QuestId)];

    /// <summary>Gets how many steps are done.</summary>
    public int DoneCount => _steps.Count(step => step.IsDone);

    /// <summary>Gets about how long the quests left take, journeys and fights alone: not the time to gather what they ask for.</summary>
    public TimeSpan Time => Span.Usual;

    /// <summary>Gets the same, from the time at best to the time at worst (D812).</summary>
    public QuestSpan Span { get; private set; }

    /// <summary>Gets whether all it is drawn from was measured on the bot's own steps.</summary>
    public bool IsTimeMeasured => _kinds.All(_times.IsMeasured);

    private DofusPath(GameTables tables, QuestPlanner planner, DofusSource source, CharacterState? state, CriterionFacts facts, QuestTimes times)
    {
        _tables = tables;
        _planner = planner;
        _state = state;
        _facts = facts;
        _times = times;
        Source = source;
    }

    /// <summary>Finds the way to a Dofus.</summary>
    /// <param name="tables">The game's tables.</param>
    /// <param name="planner">What the tables say of doing quests.</param>
    /// <param name="source">The Dofus; or any quest or achievement, as the quest or the achievement that gives one (D810).</param>
    /// <param name="state">The character; <see langword="null"/> for one that did nothing.</param>
    /// <param name="now">The moment, which says whether the account is still subscribed.</param>
    /// <param name="times">How long the steps took; <see langword="null"/> for the round figures.</param>
    /// <returns>Its way; without a step for one the game's data give no source.</returns>
    public static DofusPath Of(GameTables tables, QuestPlanner planner, DofusSource source, CharacterState? state, DateTimeOffset now, QuestTimes? times = null)
    {
        return Of(tables, planner, [source], state, now, times);
    }

    /// <summary>Finds the way to several goals as one: what they share is walked once (D813).</summary>
    /// <param name="tables">The game's tables.</param>
    /// <param name="planner">What the tables say of doing quests.</param>
    /// <param name="sources">The goals, one at least.</param>
    /// <param name="state">The character; <see langword="null"/> for one that did nothing.</param>
    /// <param name="now">The moment, which says whether the account is still subscribed.</param>
    /// <param name="times">How long the steps took; <see langword="null"/> for the round figures.</param>
    /// <returns>Their way.</returns>
    public static DofusPath Of(GameTables tables, QuestPlanner planner, IReadOnlyList<DofusSource> sources, CharacterState? state, DateTimeOffset now, QuestTimes? times = null)
    {
        ArgumentNullException.ThrowIfNull(sources);
        ArgumentNullException.ThrowIfNull(tables);
        ArgumentNullException.ThrowIfNull(planner);

        // The level is asked for apart, for the highest to show whether it is met or not.
        var facts = state is null ? _nothing : QuestGates.FactsOf(planner, tables.Breeds, state, now) with { Level = 0 };
        var path = new DofusPath(tables, planner, sources[0], state, facts, times ?? new QuestTimes());

        foreach (var source in sources)
            path.Walk(source);

        foreach (var id in path.QuestsLeft)
            path.Ask(id);

        path._requirements.Sort((one, other) => one.Kind.CompareTo(other.Kind));

        return path;
    }

    /// <summary>Counts the steps left that cannot begin before a quest is done, whether they ask for it or for one behind it (D810).</summary>
    /// <param name="questId">The quest.</param>
    /// <returns>How many.</returns>
    public int CountBehind(int questId)
    {
        var behind = new HashSet<int>();
        var next = new Queue<int>([questId]);

        while (next.TryDequeue(out var id))
        {
            foreach (var (_, then) in _waits.Where(wait => wait.First == id && wait.Then != questId))
            {
                if (behind.Add(then))
                    next.Enqueue(then);
            }
        }

        return _steps.Count(step => !step.IsDone && behind.Contains(step.QuestId));
    }

    /// <summary>Finds what a quest waits for (D810).</summary>
    /// <param name="questId">The quest.</param>
    /// <returns>The first quest left to do before it; <see langword="null"/> when none is.</returns>
    public DofusStep? Before(int questId)
    {
        return _steps.Find(step => step is { IsDone: false, QuestId: > 0 } && _waits.Contains((step.QuestId, questId)));
    }

    private void Walk(DofusSource source)
    {
        if (source.AchievementId > 0 && !TryGetAchievement(source.AchievementId, out _, out _))
            WalkMonsters(source.AchievementId);
        else if (source.AchievementId > 0)
            WalkAchievement(source.AchievementId, true, false);
        else if (source.QuestId > 0)
            WalkQuest(source.QuestId, 0, true);
    }

    private bool IsFinished(int questId)
    {
        return _state?.FinishedQuests.Contains(questId) is true && !_state.Quests.ContainsKey(questId);
    }

    private bool TryGetAchievement(int id, out AchievementCatalog catalog, out Achievement achievement)
    {
        foreach (var known in new[] { _tables.Dofus.Achievements, _tables.QuestAchievements })
        {
            foreach (var candidate in known.Achievements.Span)
            {
                if (candidate.Id != id)
                    continue;

                (catalog, achievement) = (known, candidate);

                return true;
            }
        }

        (catalog, achievement) = (_tables.QuestAchievements, default);

        return false;
    }

    // A monsters' achievement asks for no quest: each of its monsters is a step of its own, met in the open or in its dungeon.
    private void WalkMonsters(int id)
    {
        foreach (var achievement in _tables.Achievements.Achievements.Span)
        {
            if (achievement.Id != id)
                continue;

            foreach (var objective in _tables.Achievements.ObjectivesOf(achievement))
            {
                if (objective.MonsterId <= 0)
                    continue;

                var isOutdoors = _planner.LairsOf(objective.MonsterId).Count > 0;
                var dungeon = isOutdoors ? null : _planner.DungeonOf(objective.MonsterId);
                var isDone = _state?.FinishedAchievements.Contains(id) is true;

                _steps.Add(new DofusStep(0, _tables.Monsters.TryGetMonster(objective.MonsterId, out var monster) ? monster.NameId : 0, isOutdoors || dungeon is not null ? QuestAutomation.Automatic : QuestAutomation.Manual) { IsAsked = true, IsDone = isDone, MonsterId = objective.MonsterId });

                if (isDone)
                    continue;

                Take(QuestStepKind.Place, 1);

                if (dungeon is { } held)
                    Enter(held);
                else
                    Take(QuestStepKind.Fight, 1);
            }
        }
    }

    private void WalkAchievement(int id, bool isAsked, bool isDone, int forId = 0)
    {
        if (!TryGetAchievement(id, out var catalog, out var achievement) || !_opened.Add(id))
            return;

        isDone |= _state?.FinishedAchievements.Contains(id) is true;

        // Several under one identifier are the ways to meet it.
        foreach (var ways in catalog.ObjectivesOf(achievement).ToArray().GroupBy(objective => objective.Id))
            WalkObjective([.. ways], achievement, isAsked, isDone, forId);
    }

    private void WalkObjective(AchievementObjective[] ways, in Achievement achievement, bool isAsked, bool isDone, int forId)
    {
        var quests = ways.Where(way => way.QuestId > 0).ToList();

        if (Array.Find(ways, way => way.AchievementId > 0) is { AchievementId: > 0 } nested && TryGetAchievement(nested.AchievementId, out _, out _))
        {
            WalkAchievement(nested.AchievementId, isAsked, isDone, forId);
        }
        else if (quests.Count > 0)
        {
            var chosen = quests.OrderByDescending(way => IsFinished(way.QuestId))
                .ThenByDescending(way => _state?.Quests.ContainsKey(way.QuestId) is true)
                .ThenByDescending(way => _tables.Quests.TryGetQuest(way.QuestId, out var quest) ? _planner.AutomationOf(quest) : QuestAutomation.Manual)
                .First();

            WalkQuest(chosen.QuestId, chosen.NameId, isAsked, isDone, forId);
        }
        else
        {
            var item = ways.Max(way => way.ItemId);

            // The quests' own achievements are read without the words of what else they ask for: their name stands for it, once.
            var nameId = ways[0].NameId is > 0 and var said ? said : achievement.NameId;

            if (item > 0 || nameId != achievement.NameId || !_steps.Exists(step => step.QuestId is 0 && step.NameId == nameId))
                _steps.Add(new DofusStep(0, nameId, QuestAutomation.Manual) { IsAsked = isAsked, IsDone = isDone || Holds(item), ItemId = item, ForId = forId });
        }
    }

    private bool Holds(int itemId)
    {
        return itemId > 0 && _facts.Items!.GetValueOrDefault(itemId) > 0;
    }

    private void WalkQuest(int id, int nameId, bool isAsked, bool isDone = false, int forId = 0)
    {
        if (forId > 0)
            _waits.Add((id, forId));

        isDone |= IsFinished(id);

        if (isAsked)
            _asked.Add(id);

        if (!_walked.Add(id))
        {
            var index = _steps.FindIndex(step => step.QuestId == id);

            if (index >= 0 && _asked.Contains(id))
                _steps[index] = _steps[index] with { IsAsked = true, ForId = isAsked ? 0 : _steps[index].ForId };

            return;
        }

        // An event's quest is not in the pack: the bot knows its name alone, from the achievement.
        if (!_tables.Quests.TryGetQuest(id, out var quest))
        {
            _steps.Add(new DofusStep(0, nameId, QuestAutomation.Manual) { IsAsked = isAsked, IsDone = isDone, ForId = forId });

            return;
        }

        var isUnderWay = _state?.Quests.ContainsKey(id) is true;

        // What was done for it shows, though nothing asks for it any more.
        foreach (var condition in _planner.CriterionOf(quest).Unmet(_nothing))
        {
            if (QuestGates.NeededBy(condition, _nothing, _planner) is { } past && IsFinished(past))
                WalkQuest(past, 0, false, false, id);
        }

        foreach (var condition in isDone || isUnderWay ? [] : _planner.CriterionOf(quest).Unmet(_facts))
        {
            if (QuestGates.NeededBy(condition, _facts, _planner) is { } needed)
                WalkQuest(needed, 0, false, false, id);
            else
                Require(condition, id);
        }

        _steps.Add(new DofusStep(id, quest.NameId, _planner.AutomationOf(quest)) { IsAsked = _asked.Contains(id), IsDone = isDone, IsUnderWay = isUnderWay && !isDone, ForId = _asked.Contains(id) ? 0 : forId });
    }

    private void Require(CriterionCondition condition, int questId)
    {
        switch (condition)
        {
            case { Code: "PL" or "PJ" or "Pj" }:
                return;
            case { Code: "OA", Value: { } achievement } when TryGetAchievement((int)achievement, out _, out _):
                WalkAchievement((int)achievement, false, false, questId);
                return;
            case { Code: "PO", Comparison: '=' or '>', Value: { } item }:
                Require(new DofusRequirement(DofusRequirementKind.Item, (int)item, 0, false, questId));
                return;
            case { Code: "PZ" }:
                Require(new DofusRequirement(DofusRequirementKind.Subscription, 0, 0, false, questId));
                return;
            default:
                Require(new DofusRequirement(DofusRequirementKind.Other, 0, 0, false, questId));
                return;
        }
    }

    // The highest level of a same thing stands for the others.
    private void Require(DofusRequirement asked)
    {
        var index = _requirements.FindIndex(other => other.Kind == asked.Kind && other.Id == asked.Id && (asked.Kind is not DofusRequirementKind.Other || other.QuestId == asked.QuestId));

        if (index < 0)
            _requirements.Add(asked);
        else if (_requirements[index].Level < asked.Level)
            _requirements[index] = asked;
    }

    private void RequireLevel(DofusRequirementKind kind, int id, int level, int? held, int questId)
    {
        // Everyone has every profession at its first level, and the client's own "profession" of the recipes that take none.
        if (kind is DofusRequirementKind.Job && (level <= 1 || id is NoJob))
            return;

        Require(new DofusRequirement(kind, id, level, _state is null ? null : held >= level, questId));
    }

    private int JobLevel(int jobId)
    {
        return _state is null ? 0 : jobId is 0 ? _state.Jobs.Values.Select(job => job.Level).DefaultIfEmpty().Max() : _state.Jobs.TryGetValue(jobId, out var job) ? job.Level : 0;
    }

    private void Take(QuestStepKind kind, int count)
    {
        _kinds.Add(kind);
        Span += _times.Of(kind) * count;
    }

    private void Enter(int dungeonId)
    {
        if (_dungeons.Add(dungeonId) && _tables.Dungeons.TryGetDungeon(dungeonId, out var found))
            Take(QuestStepKind.Room, found.RoomCount);
    }

    // What a quest left asks of the character, where it goes and how long it takes.
    private void Ask(int id)
    {
        if (!_tables.Quests.TryGetQuest(id, out var quest))
            return;

        var criterion = _state?.Quests.ContainsKey(id) is true ? "" : _tables.Quests.CriterionOf(id);
        var levels = _planner.CriterionOf(quest).Unmet(_facts).Where(condition => condition is { Code: "PL", Comparison: '>', Value: not null }).Select(condition => (int)condition.Value! + 1);

        RequireLevel(DofusRequirementKind.Level, 0, levels.Append(quest.Level).Max(), _state?.Level, id);

        foreach (Match job in Jobs().Matches(criterion))
        {
            var jobId = int.TryParse(job.Groups[2].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var named) ? named : 0;
            var level = int.Parse(job.Groups[3].Value, CultureInfo.InvariantCulture) + (job.Groups[1].Value is ">" ? 1 : 0);

            RequireLevel(DofusRequirementKind.Job, jobId, level, JobLevel(jobId), id);
        }

        if (Sides().IsMatch(criterion))
            Require(new DofusRequirement(DofusRequirementKind.Side, 0, 0, null, id));

        foreach (var objective in _tables.Quests.ObjectivesOf(quest))
        {
            if (_state is not null && _planner.ProgressOf(_state, objective.Id) > 0)
                continue;

            var prey = QuestPlanner.PreyOf(quest, objective);

            Take(prey > 0 || !(objective.IsTalk || objective.Kind is QuestObjectiveKind.Craft) ? QuestStepKind.Place : objective.IsTalk ? QuestStepKind.Talk : QuestStepKind.Craft, 1);

            if (objective.Kind is QuestObjectiveKind.Craft && _tables.Recipes.LinesOf(objective.Target) is [var line, ..] && _tables.Items.TryGetItem(objective.Target, out var crafted))
                RequireLevel(DofusRequirementKind.Job, line.JobId, crafted.Level, JobLevel(line.JobId), id);

            // Beaten one after another, each takes its fight at worst; at once, one is enough.
            if (prey > 0)
                Take(QuestStepKind.Fight, objective.Kind is QuestObjectiveKind.BeatAtOnce ? 1 : Math.Max(1, objective.Detail));

            if ((prey > 0 && _planner.LairsOf(prey).Count is 0 ? _planner.DungeonOf(prey) : objective.MapId > 0 ? _planner.DungeonAt(objective.MapId) : null) is { } dungeon)
                Enter(dungeon);
        }
    }

    [GeneratedRegex(@"P[Jj]([=>])(a|\d+),(\d+)")]
    private static partial Regex Jobs();

    [GeneratedRegex("P[sr]=[1-9]")]
    private static partial Regex Sides();
}
