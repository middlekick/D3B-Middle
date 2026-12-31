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

    // ponytail: round figures, not measured on quests. A step's journey is some 25 maps at the 3.7 s HarvestCircuits counts for one,
    // a fight the eight turns and the pause FarmEstimator counts; durations kept from real runs would replace them.
    private static readonly TimeSpan _journey = TimeSpan.FromSeconds(90);
    private static readonly TimeSpan _fight = TimeSpan.FromMinutes(2);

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
    public TimeSpan Time { get; private set; }

    private DofusPath(GameTables tables, QuestPlanner planner, DofusSource source, CharacterState? state, CriterionFacts facts)
    {
        _tables = tables;
        _planner = planner;
        _state = state;
        _facts = facts;
        Source = source;
    }

    /// <summary>Finds the way to a Dofus.</summary>
    /// <param name="tables">The game's tables.</param>
    /// <param name="planner">What the tables say of doing quests.</param>
    /// <param name="source">The Dofus.</param>
    /// <param name="state">The character; <see langword="null"/> for one that did nothing.</param>
    /// <param name="now">The moment, which says whether the account is still subscribed.</param>
    /// <returns>Its way; without a step for one the game's data give no source.</returns>
    public static DofusPath Of(GameTables tables, QuestPlanner planner, DofusSource source, CharacterState? state, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(tables);
        ArgumentNullException.ThrowIfNull(planner);

        // The level is asked for apart, for the highest to show whether it is met or not.
        var facts = state is null ? _nothing : QuestGates.FactsOf(planner, tables.Breeds, state, now) with { Level = 0 };
        var path = new DofusPath(tables, planner, source, state, facts);

        if (source.AchievementId > 0)
            path.WalkAchievement(source.AchievementId, true, false);
        else if (source.QuestId > 0)
            path.WalkQuest(source.QuestId, 0, true);

        foreach (var id in path.QuestsLeft)
            path.Ask(id);

        path._requirements.Sort((one, other) => one.Kind.CompareTo(other.Kind));

        return path;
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

    private void WalkAchievement(int id, bool isAsked, bool isDone)
    {
        if (!TryGetAchievement(id, out var catalog, out var achievement) || !_opened.Add(id))
            return;

        isDone |= _state?.FinishedAchievements.Contains(id) is true;

        // Several under one identifier are the ways to meet it.
        foreach (var ways in catalog.ObjectivesOf(achievement).ToArray().GroupBy(objective => objective.Id))
            WalkObjective([.. ways], achievement, isAsked, isDone);
    }

    private void WalkObjective(AchievementObjective[] ways, in Achievement achievement, bool isAsked, bool isDone)
    {
        var quests = ways.Where(way => way.QuestId > 0).ToList();

        if (Array.Find(ways, way => way.AchievementId > 0) is { AchievementId: > 0 } nested && TryGetAchievement(nested.AchievementId, out _, out _))
        {
            WalkAchievement(nested.AchievementId, isAsked, isDone);
        }
        else if (quests.Count > 0)
        {
            var chosen = quests.OrderByDescending(way => IsFinished(way.QuestId))
                .ThenByDescending(way => _state?.Quests.ContainsKey(way.QuestId) is true)
                .ThenByDescending(way => _tables.Quests.TryGetQuest(way.QuestId, out var quest) ? _planner.AutomationOf(quest) : QuestAutomation.Manual)
                .First();

            WalkQuest(chosen.QuestId, chosen.NameId, isAsked, isDone);
        }
        else
        {
            var item = ways.Max(way => way.ItemId);

            // The quests' own achievements are read without the words of what else they ask for: their name stands for it, once.
            var nameId = ways[0].NameId is > 0 and var said ? said : achievement.NameId;

            if (item > 0 || nameId != achievement.NameId || !_steps.Exists(step => step.QuestId is 0 && step.NameId == nameId))
                _steps.Add(new DofusStep(0, nameId, QuestAutomation.Manual) { IsAsked = isAsked, IsDone = isDone || Holds(item), ItemId = item });
        }
    }

    private bool Holds(int itemId)
    {
        return itemId > 0 && _facts.Items!.GetValueOrDefault(itemId) > 0;
    }

    private void WalkQuest(int id, int nameId, bool isAsked, bool isDone = false)
    {
        isDone |= IsFinished(id);

        if (isAsked)
            _asked.Add(id);

        if (!_walked.Add(id))
        {
            var index = _steps.FindIndex(step => step.QuestId == id);

            if (index >= 0 && _asked.Contains(id))
                _steps[index] = _steps[index] with { IsAsked = true };

            return;
        }

        // An event's quest is not in the pack: the bot knows its name alone, from the achievement.
        if (!_tables.Quests.TryGetQuest(id, out var quest))
        {
            _steps.Add(new DofusStep(0, nameId, QuestAutomation.Manual) { IsAsked = isAsked, IsDone = isDone });

            return;
        }

        var isUnderWay = _state?.Quests.ContainsKey(id) is true;

        // What was done for it shows, though nothing asks for it any more.
        foreach (var condition in _planner.CriterionOf(quest).Unmet(_nothing))
        {
            if (QuestGates.NeededBy(condition, _nothing, _planner) is { } past && IsFinished(past))
                WalkQuest(past, 0, false);
        }

        foreach (var condition in isDone || isUnderWay ? [] : _planner.CriterionOf(quest).Unmet(_facts))
        {
            if (QuestGates.NeededBy(condition, _facts, _planner) is { } needed)
                WalkQuest(needed, 0, false);
            else
                Require(condition, id);
        }

        _steps.Add(new DofusStep(id, quest.NameId, _planner.AutomationOf(quest)) { IsAsked = _asked.Contains(id), IsDone = isDone, IsUnderWay = isUnderWay && !isDone });
    }

    private void Require(CriterionCondition condition, int questId)
    {
        switch (condition)
        {
            case { Code: "PL" or "PJ" or "Pj" }:
                return;
            case { Code: "OA", Value: { } achievement } when TryGetAchievement((int)achievement, out _, out _):
                WalkAchievement((int)achievement, false, false);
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

            Time += _journey;

            var prey = QuestPlanner.PreyOf(quest, objective);

            if (objective.Kind is QuestObjectiveKind.Craft && _tables.Recipes.LinesOf(objective.Target) is [var line, ..] && _tables.Items.TryGetItem(objective.Target, out var crafted))
                RequireLevel(DofusRequirementKind.Job, line.JobId, crafted.Level, JobLevel(line.JobId), id);

            // Beaten one after another, each takes its fight at worst; at once, one is enough.
            if (prey > 0)
                Time += _fight * (objective.Kind is QuestObjectiveKind.BeatAtOnce ? 1 : Math.Max(1, objective.Detail));

            if ((prey > 0 && _planner.LairsOf(prey).Count is 0 ? _planner.DungeonOf(prey) : objective.MapId > 0 ? _planner.DungeonAt(objective.MapId) : null) is { } dungeon
                && _dungeons.Add(dungeon) && _tables.Dungeons.TryGetDungeon(dungeon, out var found))
                Time += _fight * found.RoomCount;
        }
    }

    [GeneratedRegex(@"P[Jj]([=>])(a|\d+),(\d+)")]
    private static partial Regex Jobs();

    [GeneratedRegex("P[sr]=[1-9]")]
    private static partial Regex Sides();
}
