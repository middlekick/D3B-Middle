using D3B.Bot.Characters;
using D3B.Bot.Fighting;
using D3B.Bot.Movement;
using D3B.Data.Breeds;
using D3B.Data.Quests;
using D3B.Engine.Criteria;

namespace D3B.Bot.Quests;

/// <summary>
/// Judges which quests a character may start, and which others it must do before (D648): the quests' start criteria answered on what
/// the character finished, has under way and is, at one moment.
/// </summary>
/// <remarks>A quest asked for is judged in its turn, so that a gate names the whole chain. Answers are kept: one instance serves one state.</remarks>
public sealed class QuestGates
{
    private readonly QuestCatalog _quests;
    private readonly QuestPlanner _planner;
    private readonly CriterionFacts _facts;
    private readonly QuestAutomation _least;
    private readonly Dictionary<int, QuestGate> _gates = [];

    private QuestGates(QuestCatalog quests, QuestPlanner planner, CriterionFacts facts, QuestAutomation least)
    {
        _quests = quests;
        _planner = planner;
        _facts = facts;
        _least = least;
    }

    /// <summary>Gets the judge of a character's quests, as it stands now.</summary>
    /// <param name="quests">The pack's quests.</param>
    /// <param name="planner">What the tables say of doing them.</param>
    /// <param name="breeds">The pack's classes: some quests are one class's.</param>
    /// <param name="state">The character.</param>
    /// <param name="now">The moment, which says whether the account is still subscribed.</param>
    /// <param name="least">How much of a quest the bot must do for it to be worth starting for another.</param>
    /// <returns>The judge.</returns>
    public static QuestGates Of(QuestCatalog quests, QuestPlanner planner, BreedCatalog breeds, CharacterState state, DateTimeOffset now, QuestAutomation least)
    {
        ArgumentNullException.ThrowIfNull(quests);
        ArgumentNullException.ThrowIfNull(planner);
        ArgumentNullException.ThrowIfNull(breeds);
        ArgumentNullException.ThrowIfNull(state);

        return new QuestGates(quests, planner, FactsOf(planner, breeds, state, now), least);
    }

    /// <summary>Gets what a character's start criteria are answered on.</summary>
    /// <param name="planner">What the tables say of doing quests.</param>
    /// <param name="breeds">The pack's classes.</param>
    /// <param name="state">The character.</param>
    /// <param name="now">The moment, which says whether the account is still subscribed.</param>
    /// <returns>What is known of it.</returns>
    internal static CriterionFacts FactsOf(QuestPlanner planner, BreedCatalog breeds, CharacterState state, DateTimeOffset now)
    {
        return WorldTravel.FactsOf(state, now) with
        {
            // A map or a zone asked for is where the quest starts, where the bot goes: not where the character stands.
            MapId = null,
            SubAreaId = null,
            Subscribed = state.SubscriptionEnd is null ? null : state.IsSubscribedAt(now),
            FinishedQuests = state.FinishedQuests,
            ActiveQuests = state.Quests.Keys.ToHashSet(),
            FinishedAchievements = state.FinishedAchievements,
            Breed = GroupJudge.BreedOf(state, breeds),
            ObjectiveProgress = objective => planner.ProgressOf(state, objective),

            // Its meaning is not known; the owner's character finished 14 quests that ask it, and it is asked with no other value.
            StartFlag = 1,
        };
    }

    /// <summary>Gets the quest that would meet a condition once done, or under way.</summary>
    /// <param name="condition">The condition, which fails.</param>
    /// <param name="facts">What it was answered on.</param>
    /// <param name="planner">What the tables say of doing quests.</param>
    /// <returns>The quest's id; null when none would.</returns>
    internal static int? NeededBy(CriterionCondition condition, CriterionFacts facts, QuestPlanner planner)
    {
        if (condition is { Code: "Qo", Comparison: '>' or '=', Value: { } objective } && planner.QuestOf((int)objective) is { } owner)
            return condition.Comparison is '=' && facts.FinishedQuests!.Contains(owner) ? null : owner;

        if (condition is not { Code: "Qf" or "QF" or "Qa", Value: { } value } || condition.Comparison is not ('=' or '>'))
            return null;

        return condition.Code is "Qa" && facts.FinishedQuests!.Contains((int)value) ? null : (int)value;
    }

    /// <summary>Judges a quest the character has not started.</summary>
    /// <param name="quest">The quest.</param>
    /// <returns>What stands before it.</returns>
    public QuestGate GateOf(in Quest quest)
    {
        if (_gates.TryGetValue(quest.Id, out var known))
            return known;

        // A quest that asks for itself in the end is never open.
        _gates[quest.Id] = new QuestGate(QuestAccess.Closed) { BlockedBy = quest.Id };

        return _gates[quest.Id] = Judge(quest);
    }

    /// <summary>Tells whether a quest may start only while another one is under way: done first, the other would close it.</summary>
    /// <param name="quest">The quest.</param>
    /// <returns>Whether it is so.</returns>
    public bool IsOnlyDuringAnother(in Quest quest)
    {
        return _planner.CriterionOf(quest).Evaluate(_facts with { ActiveQuests = new HashSet<int>() }) is CriterionAnswer.False;
    }

    private QuestGate Judge(in Quest quest)
    {
        var criterion = _planner.CriterionOf(quest);
        var starts = _quests.StartsOf(quest).ToArray().Where(start => start is { NpcId: > 0, MapId: > 0 }).DefaultIfEmpty()
            .Select(start => (Start: start, Answer: criterion.Evaluate(start.MapId > 0 ? _facts with { MapId = start.MapId } : _facts)))
            .ToList();

        foreach (var (answer, access) in new[] { (CriterionAnswer.True, QuestAccess.Open), (CriterionAnswer.Unknown, QuestAccess.Unsure) })
        {
            if (starts.FindIndex(start => start.Answer == answer) is >= 0 and var index)
                return new QuestGate(access) { Start = starts[index].Start };
        }

        var first = new List<int>();

        foreach (var condition in criterion.Unmet(_facts))
        {
            if (NeededBy(condition, _facts, _planner) is not { } id || !_quests.TryGetQuest(id, out var needed))
                return new QuestGate(QuestAccess.Closed) { Unmet = condition };

            var isActive = _facts.ActiveQuests!.Contains(id);

            if (_planner.AutomationOf(needed) < _least || (!isActive && GateOf(needed).Access is QuestAccess.Closed))
                return new QuestGate(QuestAccess.Closed) { BlockedBy = id };

            first.AddRange([.. isActive ? [] : GateOf(needed).First, id]);
        }

        // Unmet names nothing for a criterion met on no map of its starts: the map is then what fails.
        return first.Count is 0 ? new QuestGate(QuestAccess.Closed) : new QuestGate(QuestAccess.Waiting) { First = [.. first.Distinct()] };
    }
}
