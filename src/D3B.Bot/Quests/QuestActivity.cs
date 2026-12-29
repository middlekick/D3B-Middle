using System.Collections.Frozen;
using System.Collections.Immutable;
using D3B.Bot.Activities;
using D3B.Bot.Banks;
using D3B.Bot.Characters;
using D3B.Bot.Fighting;
using D3B.Bot.Fights;
using D3B.Bot.Interactives;
using D3B.Bot.Journal;
using D3B.Bot.Localization;
using D3B.Bot.Movement;
using D3B.Bot.Npcs;
using D3B.Bot.Runtime;
using D3B.Data;
using D3B.Data.Quests;
using D3B.Data.World;
using D3B.Engine.Criteria;
using D3B.Network.Relay;
using D3B.Protocol.Game;

namespace D3B.Bot.Quests;

/// <summary>Does quests: the wanted notices, the Almanax's offering, or those of the categories chosen (D645, D646).</summary>
/// <remarks>
/// Each step does one thing for one objective of one quest: a journey, a talk, an element, a step of a hunt, which is a
/// <see cref="FightActivity"/> of its own for the one monster. Whether it met the objective is the server's word alone. What the bot
/// cannot do is set aside with its reason, and the next quest follows; nothing left, the activity ends.
/// </remarks>
public sealed class QuestActivity : BotActivity
{
    private const int MostFailedJourneys = 3;
    private const int MostTalks = 4;
    private const int MostReplies = 12;
    private const int MostAsked = 3;
    private const int MostLost = 2;

    // Measured on none of the owner's bounties: groups come back within minutes (9g), a notice's monster may take longer.
    private static readonly TimeSpan _mostHunt = TimeSpan.FromMinutes(45);

    // The server says an objective met in the millisecond of what met it, measured; this leaves it a slow answer.
    private static readonly TimeSpan _metDelay = TimeSpan.FromSeconds(2);

    private readonly QuestSettings _settings;
    private readonly GameWorld _world;
    private readonly GameTables _tables;
    private readonly BankingPreferences _banking;
    private readonly QuestCatalog _quests;
    private readonly QuestPlanner _planner;
    private readonly FrozenDictionary<int, WantedNotice> _notices;
    private readonly Lazy<FrozenSet<int>> _doors;
    private readonly BusyWait _busy = new();
    private readonly RecoveryLadder _bankings = new();
    private readonly SortedDictionary<int, GameText> _aside = [];
    private readonly Dictionary<int, GameText> _shut = [];
    private readonly Dictionary<int, int> _asked = [];
    private readonly HashSet<int> _followed = [];
    private readonly Dictionary<int, QuestProgress> _asideAt = [];
    private readonly HashSet<int> _loot = [];
    private HashSet<int> _wanted = [];
    private QuestGates? _gates;
    private QuestAttempt? _attempt;
    private GameText _doing = GameText.Of(QuestTexts.Text("DoingStart"));
    private volatile ActivityReport? _report;
    private bool _offered;
    private int _done;

    /// <inheritdoc/>
    public override string Name => "Quests";

    /// <inheritdoc/>
    public override ActivityReport? Report => _report;

    /// <inheritdoc/>
    public override bool UsesTeleports => _settings.UseZaaps;

    /// <inheritdoc/>
    public override bool FightsItsFights => true;

    /// <inheritdoc/>
    public override ChallengePlay Challenges => _settings.Challenges;

    /// <inheritdoc/>
    public override IReadOnlyList<int> ChosenChallenges => _settings.ChosenChallenges;

    /// <inheritdoc/>
    public override bool IgnoresSummons => _settings.IgnoreSummons;

    private QuestAutomation Least => _settings.StartPartial ? QuestAutomation.Partial : QuestAutomation.Automatic;

    /// <summary>Initializes a new instance of the <see cref="QuestActivity"/> class.</summary>
    /// <param name="settings">The profile's settings.</param>
    /// <param name="world">The pack's world.</param>
    /// <param name="tables">The pack's tables.</param>
    /// <param name="banking">The app's banking preferences.</param>
    /// <param name="notices">The notices of the militias' boards; null, those measured.</param>
    public QuestActivity(QuestSettings settings, GameWorld world, GameTables tables, BankingPreferences? banking = null, IReadOnlyList<WantedNotice>? notices = null)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(tables);

        notices ??= WantedNotice.Measured;

        _settings = settings;
        _world = world;
        _tables = tables;
        _banking = banking ?? new BankingPreferences();
        _quests = tables.Quests;
        _planner = new QuestPlanner(_quests, world.Atlas, notices);
        _notices = notices.ToFrozenDictionary(notice => notice.QuestId);
        _doors = new Lazy<FrozenSet<int>>(() => world.Graph.Transitions.ToArray().Where(transition => transition.Type is WorldTransitionType.Interactive).Select(transition => transition.ElementId).ToFrozenSet());
        Publish(_doing);
    }

    private static ActivityException Failure(string message, string key)
    {
        return new ActivityException(message, GameText.Of(QuestTexts.Text(key)));
    }

    private static bool IsActive(CharacterState state, int questId, int objectiveId)
    {
        return state.Quests.TryGetValue(questId, out var progress) && progress.Objectives.Contains(objectiveId);
    }

    private static int Carried(CharacterState state, int itemId)
    {
        return state.Inventory.Values.Where(stack => stack.ItemId == itemId && !stack.IsWorn).Sum(stack => stack.Quantity);
    }

    private static GameTextValue NameOf(in Quest quest)
    {
        return GameTextValue.Named(quest.NameId);
    }

    /// <inheritdoc/>
    public override async Task<bool> StepAsync(BotContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (await _busy.WaitAsync(context, Failure, cancellationToken).ConfigureAwait(false) || context.State is not { MapId: not null } state)
            return true;

        var gates = _gates = QuestGates.Of(_quests, _planner, _tables.Breeds, state, context.Time.GetUtcNow(), Least);

        _wanted = Wanted(state, gates);
        CountDone(context);

        // What is offered where the character stands is taken first, a board's notices in one visit; then what another quest under
        // way opens, and would close once done (D648).
        var toStart = Startable(state, gates);

        if (toStart.Find(quest => StartMapOf(quest) == state.MapId) is { Id: > 0 } here)
            await StartAsync(context, here, cancellationToken).ConfigureAwait(false);
        else if (toStart.Find(quest => gates.IsOnlyDuringAnother(quest)) is { Id: > 0 } during)
            await StartAsync(context, during, cancellationToken).ConfigureAwait(false);
        else if (Current(state) is { Id: > 0 } current)
            await PursueAsync(context, current, cancellationToken).ConfigureAwait(false);
        else if (toStart is [var next, ..])
            await StartAsync(context, next, cancellationToken).ConfigureAwait(false);
        else if (_settings is { Mode: QuestMode.Almanax, StartNew: true } && !_offered)
            await AskOfferingAsync(context, cancellationToken).ConfigureAwait(false);
        else
            return Over(state, gates);

        return true;
    }

    /// <inheritdoc/>
    public override InterruptionResponse OnInterrupted(Interruption reason)
    {
        _busy.Reset();

        return _attempt?.Hunt?.OnInterrupted(reason) ?? InterruptionResponse.Resume;
    }

    /// <inheritdoc/>
    public override InterruptionResponse OnFightOver(FightEnd? ending, InterruptionResponse response)
    {
        if (ending is { } end)
            _loot.UnionWith(end.Items.Keys);

        if (_attempt is not { Hunt: { } hunt } attempt)
            return response;

        // The hunt regains its life after a loss; lost twice, its quest is set aside rather than the activity ended.
        hunt.OnFightOver(ending, response);

        if (ending is { Outcome: FightOutcome.Lost } && ++attempt.Lost >= MostLost && _quests.TryGetQuest(attempt.QuestId, out var quest))
            Shut(attempt.ObjectiveId, GameText.Of(QuestTexts.Text("AsideLost"), NameOf(quest)));
        else if (ending is { Outcome: FightOutcome.Won })
            attempt.Lost = 0;

        return InterruptionResponse.Resume;
    }

    /// <inheritdoc/>
    public override Task RecoverAsync(BotContext context, Interruption reason, CancellationToken cancellationToken)
    {
        return _attempt?.Hunt?.RecoverAsync(context, reason, cancellationToken) ?? base.RecoverAsync(context, reason, cancellationToken);
    }

    /// <inheritdoc/>
    public override void Restart()
    {
        _busy.Reset();
        _bankings.Reset();
        _attempt = null;
    }

    /// <inheritdoc/>
    public override bool IsFull(CharacterState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        return state.MaxWeight > 0 && state.Weight * 100L >= (long)_banking.FullAt * state.MaxWeight;
    }

    /// <inheritdoc/>
    public override bool Deposits(InventoryItem stack)
    {
        ArgumentNullException.ThrowIfNull(stack);

        // The quests' own objects are of types the bank refuses; what an objective asks for stays in the bags.
        return _loot.Contains(stack.ItemId) && _tables.Items.IsDeposited(stack.ItemId) && !_tables.Items.IsEquipment(stack.ItemId) && !IsAskedFor(stack.ItemId);
    }

    /// <inheritdoc/>
    public override async Task<bool> UnloadAsync(BotContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);

        Publish(GameText.Of(QuestTexts.Text("DoingBank")));

        var useZaaps = _banking.UseZaapsOf(false, _settings.UseZaaps);

        if (await _bankings.TryAsync(context, "the bank", token => context.BankAsync(Deposits, 0, useZaaps, token), banked => banked is BankOutcome.Done, cancellationToken).ConfigureAwait(false) is not BankOutcome.Done)
            return false;

        if (IsFull(context.State))
            throw new ActivityException("The character is still full once banked.", GameText.Of(QuestTexts.Text("FailStillFull"))) { IsFinal = true };

        return true;
    }

    private bool IsAskedFor(int itemId)
    {
        foreach (var id in _followed)
        {
            if (!_quests.TryGetQuest(id, out var quest))
                continue;

            foreach (var objective in _quests.ObjectivesOf(quest))
            {
                if (objective.TakesItems && objective.Detail == itemId)
                    return true;
            }
        }

        return false;
    }

    private bool IsWithinLevel(in Quest quest, CharacterState state)
    {
        return quest.Level <= Math.Min(_settings.MostLevel, (state.Level ?? 1) + _settings.LevelsAbove);
    }

    // The quests chosen, and those to do before them (D648).
    private HashSet<int> Wanted(CharacterState state, QuestGates gates)
    {
        var wanted = new HashSet<int>();

        foreach (var quest in _quests.Quests.Span)
        {
            if (!_settings.Includes(quest) || (state.FinishedQuests.Contains(quest.Id) && !state.Quests.ContainsKey(quest.Id)))
                continue;

            wanted.Add(quest.Id);

            if (!_settings.StartNew || state.Quests.ContainsKey(quest.Id) || !IsWithinLevel(quest, state) || _planner.AutomationOf(quest) < Least)
                continue;

            var gate = gates.GateOf(quest);

            wanted.UnionWith(gate.First);

            // One the player began that the bot cannot end is gone on with as far as it can.
            if (state.Quests.ContainsKey(gate.BlockedBy))
                wanted.Add(gate.BlockedBy);
        }

        return wanted;
    }

    // The quests started that ended since are counted and said in the journal, whoever ended them.
    private void CountDone(BotContext context)
    {
        var state = context.State;

        foreach (var id in _followed.Where(id => !state.Quests.ContainsKey(id)).ToList())
        {
            _followed.Remove(id);

            if (!state.FinishedQuests.Contains(id) || !_quests.TryGetQuest(id, out var quest))
                continue;

            _done++;
            context.Actor.Journal.Add(new ActivityNoteEntry(context.Time.GetUtcNow(), Name, GameText.Of(QuestTexts.Text("NoteDone"), NameOf(quest))));
            Publish(_doing);
        }

        foreach (var id in state.Quests.Keys)
        {
            if (_wanted.Contains(id))
                _followed.Add(id);
        }

        // A quest set aside that moved on since, by the player or by another quest, is taken up again.
        foreach (var id in _aside.Keys.Where(state.Quests.ContainsKey).ToList())
        {
            var progress = state.Quests[id];

            if (_asideAt.TryAdd(id, progress) || (_asideAt[id].StepId == progress.StepId && _asideAt[id].Objectives.SequenceEqual(progress.Objectives)))
                continue;

            _asideAt.Remove(id);
            _aside.Remove(id);
        }
    }

    // The quest to go on with: the one under way, else the lowest of those the character has.
    private Quest Current(CharacterState state)
    {
        if (_attempt is { } attempt && state.Quests.ContainsKey(attempt.QuestId) && !_aside.ContainsKey(attempt.QuestId) && _quests.TryGetQuest(attempt.QuestId, out var current))
            return current;

        var found = new List<Quest>();

        foreach (var id in state.Quests.Keys)
        {
            if (!_aside.ContainsKey(id) && _quests.TryGetQuest(id, out var quest) && _wanted.Contains(id) && IsWithinLevel(quest, state))
                found.Add(quest);
        }

        // One that opened others under way comes after them: they are often what it asks for (D648).
        return found.OrderBy(quest => found.Exists(other => _planner.IsOpenedBy(other, quest))).ThenBy(quest => quest.Level).FirstOrDefault();
    }

    private List<Quest> Startable(CharacterState state, QuestGates gates)
    {
        if (!_settings.StartNew || _settings.Mode is QuestMode.Almanax)
            return [];

        var found = new List<(Quest Quest, bool IsSure)>();

        foreach (var quest in _quests.Quests.Span)
        {
            if (!_wanted.Contains(quest.Id) || !IsWithinLevel(quest, state) || _aside.ContainsKey(quest.Id) || state.Quests.ContainsKey(quest.Id) || state.FinishedQuests.Contains(quest.Id) || _planner.AutomationOf(quest) < Least)
                continue;

            // What the bot cannot answer, an alignment for one, is tried last: the NPC or the board says no.
            if (gates.GateOf(quest).Access is var access and (QuestAccess.Open or QuestAccess.Unsure))
                found.Add((quest, access is QuestAccess.Open));
        }

        return [.. found.OrderByDescending(pair => pair.IsSure).ThenBy(pair => _planner.AsksForAnother(pair.Quest)).ThenBy(pair => pair.Quest.CategoryId).ThenBy(pair => pair.Quest.Level).ThenBy(pair => pair.Quest.Id).Select(pair => pair.Quest)];
    }

    private long StartMapOf(in Quest quest)
    {
        return _notices.TryGetValue(quest.Id, out var notice) ? notice.MapId : StartOf(quest).MapId;
    }

    // Of several starts, the one the criterion allows this character.
    private QuestStart StartOf(in Quest quest)
    {
        return _gates?.GateOf(quest).Start ?? default;
    }

    private QuestAttempt AttemptAt(int questId, int objectiveId)
    {
        if (_attempt is not { } attempt || attempt.QuestId != questId || attempt.ObjectiveId != objectiveId)
            _attempt = attempt = new QuestAttempt(questId, objectiveId);

        return attempt;
    }

    private async Task StartAsync(BotContext context, Quest quest, CancellationToken cancellationToken)
    {
        var attempt = AttemptAt(quest.Id, 0);

        Publish(GameText.Of(QuestTexts.Text("DoingTake"), NameOf(quest)));

        if (_notices.TryGetValue(quest.Id, out var notice))
        {
            if (context.State.MapId == notice.MapId)
                await TakeNoticeAsync(context, quest, notice, cancellationToken).ConfigureAwait(false);
            else if (!await GoAsync(context, attempt, [new HashSet<long> { notice.MapId }], cancellationToken).ConfigureAwait(false))
                SetAside(quest, "AsideUnreachable");

            return;
        }

        var start = StartOf(quest);

        if (!context.State.Npcs.Values.Any(npc => npc.NpcId == start.NpcId))
        {
            if (!await GoAsync(context, attempt, [new HashSet<long> { start.MapId }], cancellationToken).ConfigureAwait(false))
                SetAside(quest, "AsideNoNpc");

            return;
        }

        await TalkAsync(context, attempt, start.NpcId, mark => mark.Type is NpcReplyMark.StartsQuest && mark.Ids.Contains(quest.Id), state => state.Quests.ContainsKey(quest.Id), cancellationToken).ConfigureAwait(false);

        if (attempt.Talks >= MostTalks && !context.State.Quests.ContainsKey(quest.Id))
            SetAside(quest, "AsideNotOffered");
    }

    // As the client words it, measured on 47 notices: the notice's element used, the quest asked for, and the notice left.
    private async Task TakeNoticeAsync(BotContext context, Quest quest, WantedNotice notice, CancellationToken cancellationToken)
    {
        if (!context.State.Elements.TryGetValue(notice.ElementId, out var element) || element.EnabledSkills is not [var skill, ..]
            || await context.UseAsync(notice.ElementId, skill.SkillId, cancellationToken).ConfigureAwait(false) is not UseOutcome.Used)
        {
            SetAside(quest, "AsideRefused");

            return;
        }

        await Task.Delay(context.Delays.Display, context.Time, cancellationToken).ConfigureAwait(false);

        var answered = context.Expect((side, message, _) => side is RelayDirection.FromServer
            && (message is QuestStartedEvent started && started.QuestId == quest.Id || message is TextInformationEvent { Type: TextInformationType.Error }));

        await context.SendAsync(new WantedNoticeRequest { QuestId = quest.Id }, cancellationToken).ConfigureAwait(false);

        var taken = await answered.WaitAsync(context.Delays.Answer, cancellationToken).ConfigureAwait(false) is QuestStartedEvent;

        await MapChange.LeaveDialogAsync(context, cancellationToken).ConfigureAwait(false);

        if (!taken)
            SetAside(quest, "AsideRefused");
    }

    // The keeper offers the day's quest and no other: the server's own calendar, whose movable days the client's table spreads (D646).
    private async Task AskOfferingAsync(BotContext context, CancellationToken cancellationToken)
    {
        var attempt = AttemptAt(0, 0);

        Publish(GameText.Of(QuestTexts.Text("DoingOffering")));

        if (!context.State.Npcs.Values.Any(npc => npc.NpcId is AlmanaxTemple.KeeperNpcId))
        {
            if (!await GoAsync(context, attempt, [new HashSet<long> { AlmanaxTemple.KeeperMapId }], cancellationToken).ConfigureAwait(false))
                throw Failure("The Almanax's temple cannot be reached.", "FailTemple");

            return;
        }

        bool Offers(NpcReplyMark mark)
        {
            return mark.Type is NpcReplyMark.StartsQuest && mark.Ids.Any(id => _quests.TryGetQuest(id, out var quest) && quest.CategoryId is QuestCategory.Almanax);
        }

        bool Has(CharacterState state)
        {
            return state.Quests.Keys.Any(id => _quests.TryGetQuest(id, out var quest) && quest.CategoryId is QuestCategory.Almanax);
        }

        await TalkAsync(context, attempt, AlmanaxTemple.KeeperNpcId, Offers, Has, cancellationToken).ConfigureAwait(false);

        _offered = Has(context.State) || attempt.Talks >= MostTalks;
    }

    private async Task PursueAsync(BotContext context, Quest quest, CancellationToken cancellationToken)
    {
        var progress = context.State.Quests[quest.Id];

        if (progress.StepId is null || progress.Objectives.IsEmpty)
        {
            await AskDetailsAsync(context, quest, cancellationToken).ConfigureAwait(false);

            return;
        }

        _asked.Remove(quest.Id);

        var reason = GameText.Of(QuestTexts.Text("AsideUnknown"), NameOf(quest));

        foreach (var id in progress.Objectives)
        {
            if (_shut.TryGetValue(id, out var shut))
            {
                reason = shut;

                continue;
            }

            if (ObjectiveOf(quest, id) is { Id: > 0 } objective)
            {
                await PursueAsync(context, quest, objective, cancellationToken).ConfigureAwait(false);

                return;
            }
        }

        _aside[quest.Id] = reason;
        Publish(_doing);
    }

    private QuestObjective ObjectiveOf(in Quest quest, int id)
    {
        foreach (var objective in _quests.ObjectivesOf(quest))
        {
            if (objective.Id == id)
                return objective;
        }

        return default;
    }

    // The server lists a quest under way without its step until the client asks, and says a new step's objectives when asked again.
    private async Task AskDetailsAsync(BotContext context, Quest quest, CancellationToken cancellationToken)
    {
        var asked = _asked.GetValueOrDefault(quest.Id);

        if (asked >= MostAsked)
        {
            SetAside(quest, "AsideUnknown");

            return;
        }

        _asked[quest.Id] = asked + 1;

        var answered = context.Expect((side, message, _) => side is RelayDirection.FromServer && message is QuestDetailsEvent { Quest: { } details } && details.QuestId == quest.Id);

        await context.SendAsync(new QuestDetailsRequest { QuestId = quest.Id }, cancellationToken).ConfigureAwait(false);
        await answered.WaitAsync(context.Delays.Answer, cancellationToken).ConfigureAwait(false);
    }

    private async Task PursueAsync(BotContext context, Quest quest, QuestObjective objective, CancellationToken cancellationToken)
    {
        var attempt = AttemptAt(quest.Id, objective.Id);
        var places = _planner.PlacesOf(quest, objective, context.Time.GetLocalNow());

        if (QuestPlanner.PreyOf(quest, objective) is > 0 and var prey)
        {
            await HuntAsync(context, quest, objective, attempt, prey, cancellationToken).ConfigureAwait(false);
        }
        else if (objective.IsTalk && objective.Kind is not QuestObjectiveKind.BringSouls)
        {
            await MeetAsync(context, quest, objective, attempt, places, cancellationToken).ConfigureAwait(false);
        }
        else if (objective.Kind is QuestObjectiveKind.DiscoverMap or QuestObjectiveKind.DiscoverSubArea)
        {
            await DiscoverAsync(context, quest, objective, attempt, places, cancellationToken).ConfigureAwait(false);
        }
        else if (objective.Kind is QuestObjectiveKind.Free or QuestObjectiveKind.Escort && places.Count > 0)
        {
            await TryPlaceAsync(context, quest, objective, attempt, places, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            Shut(objective.Id, ManualReason(quest, objective));
        }
    }

    private static GameText ManualReason(in Quest quest, in QuestObjective objective)
    {
        // Only a free text or a map to discover says in words what to do; the others are told by their kind.
        return objective.Kind is QuestObjectiveKind.Free or QuestObjectiveKind.DiscoverMap
            ? GameText.Of(QuestTexts.Text("AsideManual"), NameOf(quest), GameTextValue.Named(objective.Target))
            : GameText.Of(QuestTexts.Text($"Aside{(objective.Kind is QuestObjectiveKind.Craft or QuestObjectiveKind.BringSouls ? objective.Kind : QuestObjectiveKind.Free)}"), NameOf(quest));
    }

    private async Task HuntAsync(BotContext context, Quest quest, QuestObjective objective, QuestAttempt attempt, int prey, CancellationToken cancellationToken)
    {
        var name = GameTextValue.Named(_tables.Monsters.TryGetMonster(prey, out var monster) ? monster.NameId : 0);
        var lairs = _planner.LairsOf(prey);

        if (lairs.Count is 0)
        {
            Shut(objective.Id, GameText.Of(QuestTexts.Text("AsideNoLair"), NameOf(quest), name));

            return;
        }

        if (attempt.Hunt is null)
        {
            attempt.HuntSince = context.Time.GetUtcNow();
            attempt.Hunt = HuntFor([prey], lairs, objective.Kind is QuestObjectiveKind.BeatAtOnce ? Math.Clamp(objective.Detail, 1, 8) : 1);
        }

        Publish(GameText.Of(QuestTexts.Text("DoingHunt"), NameOf(quest), name));

        if (!await StepHuntAsync(context, attempt, attempt.Hunt, cancellationToken).ConfigureAwait(false))
            Shut(objective.Id, GameText.Of(QuestTexts.Text("AsideNotFound"), NameOf(quest), name));
    }

    private FightActivity HuntFor(IReadOnlyList<int> monsters, IReadOnlyList<int> subAreas, int least)
    {
        return new FightActivity(
            new FightSettings
            {
                Mode = FightMode.Chosen,
                Monsters = monsters,
                LeastMonsters = least,
                Place = FightPlace.Chosen,
                SubAreas = subAreas,
                IsolatedMaps = true,
                Heal = _settings.Heal,
                HealBelow = _settings.HealBelow,
                Food = _settings.Food,
                UseZaaps = _settings.UseZaaps,
                GoOnFull = true,
                Challenges = _settings.Challenges,
                IgnoreSummons = _settings.IgnoreSummons,
            },
            _world,
            _tables,
            banking: _banking);
    }

    // False once the hunt lasted too long with nothing, or cannot go on.
    private static async Task<bool> StepHuntAsync(BotContext context, QuestAttempt attempt, FightActivity hunt, CancellationToken cancellationToken)
    {
        if (context.Time.GetUtcNow() - attempt.HuntSince > _mostHunt)
            return false;

        try
        {
            await hunt.StepAsync(context, cancellationToken).ConfigureAwait(false);
        }
        catch (ActivityException)
        {
            return false;
        }

        return true;
    }

    // Brings together what the quest's NPCs ask for and the bags lack, before going to them (D649): from the bank when it holds it
    // all, else from the monsters that drop it. False when nothing is missing, or nothing more can be had.
    private async Task<bool> GatherAsync(BotContext context, Quest quest, QuestAttempt attempt, CancellationToken cancellationToken)
    {
        var missing = new List<QuestObjective>();

        foreach (var objective in _quests.ObjectivesOf(quest))
        {
            if (objective.TakesItems && !_shut.ContainsKey(objective.Id) && IsActive(context.State, quest.Id, objective.Id) && Carried(context.State, objective.Detail) < objective.Count)
                missing.Add(objective);
        }

        if (missing.Count is 0)
            return false;

        if (missing.Find(objective => _tables.Items.IsDeposited(objective.Detail) && !attempt.Fetched.Contains(objective.Detail)) is { Id: > 0 } banked)
        {
            attempt.Fetched.Add(banked.Detail);
            Publish(GameText.Of(QuestTexts.Text("DoingFetch"), NameOf(quest), GameTextValue.Item(banked.Detail)));

            if (await FetchAsync(context, banked.Detail, banked.Count, cancellationToken).ConfigureAwait(false))
                return true;
        }

        var held = missing.Sum(objective => Carried(context.State, objective.Detail));
        var sought = missing.ConvertAll(objective => objective.Detail);

        if (held > attempt.Gathered)
            attempt.HuntSince = context.Time.GetUtcNow();

        attempt.Gathered = held;

        // Drawn again as each item is complete, for the monsters of those left.
        if (attempt.Hunt is null || !attempt.Sought.SequenceEqual(sought))
        {
            attempt.HuntSince = context.Time.GetUtcNow();
            attempt.Sought = sought;
            attempt.Hunt = HuntOf(context, missing);
        }

        var next = missing[0];

        Publish(GameText.Of(QuestTexts.Text("DoingGather"), NameOf(quest), GameTextValue.Number(Carried(context.State, next.Detail)), GameTextValue.Number(next.Count), GameTextValue.Item(next.Detail)));

        if (attempt.Hunt is { } hunt && await StepHuntAsync(context, attempt, hunt, cancellationToken).ConfigureAwait(false))
            return true;

        foreach (var objective in missing.Where(objective => attempt.Hunt is null || DroppersOf(context, objective.Detail).Count > 0))
            Shut(objective.Id, GameText.Of(QuestTexts.Text("AsideMissing"), NameOf(quest), GameTextValue.Number(objective.Count - Carried(context.State, objective.Detail)), GameTextValue.Item(objective.Detail)));

        return true;
    }

    // The hunt for what drops items, in the best place in reach; null when nothing the character may fight drops any (D649).
    private FightActivity? HuntOf(BotContext context, List<QuestObjective> missing)
    {
        var state = context.State;
        var now = context.Time.GetUtcNow();
        var lacking = missing.GroupBy(objective => objective.Detail).ToDictionary(item => item.Key, item => item.Max(objective => objective.Count) - Carried(state, item.Key));

        // A dungeon's sub-area ranks first for its monsters, and holds no group to attack: measured, the Kankreblath's hideout for Cindy Cah's quest.
        var ranking = DropPlanner.Rank(new FightSettings(), _world.Atlas, _world.Graph, _tables.Monsters, _tables.Drops, FactsOf(context), state.IsSubscribedAt(now), lacking)
            .Where(place => !_tables.Dungeons.SubAreas.Span.Contains(place.SubAreaId))
            .ToList();

        if (ranking.Count is 0)
            return null;

        var drawn = PlaceRotation.Draw(ranking, [ranking[0].SubAreaId], 1, SubAreaReach.Of(context, _world.Atlas), Random.Shared);

        return HuntFor([.. lacking.Keys.SelectMany(item => DroppersOf(context, item)).Distinct()], drawn.Count > 0 ? [.. drawn] : [ranking[0].SubAreaId], 1);
    }

    // The monsters that drop an item as the quests stand: most quests' items drop only while their objective is under way.
    private List<int> DroppersOf(BotContext context, int itemId)
    {
        var facts = FactsOf(context) with { MapId = null, SubAreaId = null, AreaId = null };

        return [.. _tables.Drops.DropsOfItem(itemId).Where(drop => _tables.Drops.CriterionOf(drop) is not { } text || Criterion.Parse(text).Evaluate(facts) is not CriterionAnswer.False).Select(drop => drop.MonsterId).Distinct()];
    }

    private CriterionFacts FactsOf(BotContext context)
    {
        var state = context.State;

        return WorldTravel.FactsOf(state, context.Time.GetUtcNow()) with
        {
            FinishedQuests = state.FinishedQuests,
            ActiveQuests = state.Quests.Keys.ToHashSet(),
            ObjectiveProgress = objective => _planner.ProgressOf(state, objective),
        };
    }

    private async Task MeetAsync(BotContext context, Quest quest, QuestObjective objective, QuestAttempt attempt, IReadOnlyList<IReadOnlySet<long>> places, CancellationToken cancellationToken)
    {
        if (objective.TakesItems && await GatherAsync(context, quest, attempt, cancellationToken).ConfigureAwait(false))
            return;

        Publish(GameText.Of(QuestTexts.Text("DoingTalk"), NameOf(quest)));

        if (!context.State.Npcs.Values.Any(npc => npc.NpcId == objective.Target))
        {
            if (!await GoAsync(context, attempt, places, cancellationToken).ConfigureAwait(false))
                Shut(objective.Id, GameText.Of(QuestTexts.Text("AsideNoNpc"), NameOf(quest)));

            return;
        }

        await TalkAsync(context, attempt, objective.Target, Meets(context, quest, objective), state => !IsActive(state, quest.Id, objective.Id), cancellationToken).ConfigureAwait(false);

        if (attempt.Talks >= MostTalks && IsActive(context.State, quest.Id, objective.Id))
            Shut(objective.Id, GameText.Of(QuestTexts.Text("AsideNoReply"), NameOf(quest)));
    }

    private static Func<NpcReplyMark, bool> Meets(BotContext context, Quest quest, QuestObjective objective)
    {
        return mark => mark.Type is NpcReplyMark.MeetsObjectives && mark.Ids.Contains(objective.Id)
            || mark.Type is NpcReplyMark.FinishesStep && context.State.Quests.TryGetValue(quest.Id, out var progress) && progress.StepId is { } step && mark.Ids.Contains(step);
    }

    private async Task DiscoverAsync(BotContext context, Quest quest, QuestObjective objective, QuestAttempt attempt, IReadOnlyList<IReadOnlySet<long>> places, CancellationToken cancellationToken)
    {
        Publish(GameText.Of(QuestTexts.Text("DoingGo"), NameOf(quest)));

        var sought = objective.Kind is QuestObjectiveKind.DiscoverMap
            ? places
            : [_world.Atlas.Positions.ToArray().Where(position => position.SubAreaId == objective.Target && _world.Graph.Contains(position.MapId)).Select(position => position.MapId).ToHashSet()];

        // One map of a sub-area discovers it: the server says so as the character comes in.
        if (context.State.MapId is { } here && sought.Any(maps => maps.Contains(here)) && await IsMetAsync(context, quest, objective, cancellationToken).ConfigureAwait(false))
            return;

        if (attempt.Visited.Count > MostTalks || !await GoAsync(context, attempt, sought, cancellationToken).ConfigureAwait(false))
            Shut(objective.Id, GameText.Of(QuestTexts.Text("AsideUnreachable"), NameOf(quest)));
    }

    // An objective said by a text alone: on its map, the NPCs whose replies the server marks for it, then the elements that are
    // neither a door nor a craft's, each once. Bringing a notice's monster back is one of them, and so is praying at an altar.
    private async Task TryPlaceAsync(BotContext context, Quest quest, QuestObjective objective, QuestAttempt attempt, IReadOnlyList<IReadOnlySet<long>> places, CancellationToken cancellationToken)
    {
        Publish(GameText.Of(QuestTexts.Text("DoingTry"), NameOf(quest), objective.Kind is QuestObjectiveKind.Free ? GameTextValue.Named(objective.Target) : GameTextValue.Of("")));

        var state = context.State;

        if (state.MapId is { } mapId && places.Any(maps => maps.Contains(mapId)) && !attempt.Visited.Contains(mapId))
        {
            // The jailers measured are their map's first NPC, and the server numbers a map's NPCs downwards.
            if (state.Npcs.Values.OrderByDescending(npc => npc.ActorId).FirstOrDefault(npc => attempt.Met.Add((mapId, npc.ActorId))) is { } npc)
            {
                await TalkAsync(context, attempt, npc.NpcId, Meets(context, quest, objective), now => !IsActive(now, quest.Id, objective.Id), cancellationToken).ConfigureAwait(false);

                return;
            }

            if (state.Elements.Values.FirstOrDefault(element => !_doors.Value.Contains(element.ElementId) && element.EnabledSkills.Any(IsPlain) && attempt.Used.Add(element.ElementId)) is { } found)
            {
                await context.UseAsync(found.ElementId, found.EnabledSkills.First(IsPlain).SkillId, cancellationToken).ConfigureAwait(false);

                // What opened, a storage or a zaap's list, is left; a use that met nothing leaves the next element its turn.
                if (!await IsMetAsync(context, quest, objective, cancellationToken).ConfigureAwait(false) && context.State.IsInDialog)
                    await Recovery.SettleAsync(context, cancellationToken).ConfigureAwait(false);

                return;
            }
        }

        if (!await GoAsync(context, attempt, places, cancellationToken).ConfigureAwait(false))
            Shut(objective.Id, ManualReason(quest, objective));
    }

    // A skill of no profession: the client's table files under the first job those anyone has.
    private bool IsPlain(ElementSkill skill)
    {
        return !_tables.Jobs.TryGetSkill(skill.SkillId, out var known) || known is { JobId: <= 1, GatheredItemId: <= 0 };
    }

    private static Task<bool> IsMetAsync(BotContext context, Quest quest, QuestObjective objective, CancellationToken cancellationToken)
    {
        return context.WaitUntilAsync(state => !IsActive(state, quest.Id, objective.Id), _metDelay, cancellationToken);
    }

    // Goes to the nearest map left to look on, the surest places first: false once none is.
    private static async Task<bool> GoAsync(BotContext context, QuestAttempt attempt, IReadOnlyList<IReadOnlySet<long>> places, CancellationToken cancellationToken)
    {
        if (context.State.MapId is { } here && places.Any(maps => maps.Contains(here)))
            attempt.Visited.Add(here);

        var left = places.Select(maps => maps.Where(map => !attempt.Visited.Contains(map)).ToHashSet()).FirstOrDefault(maps => maps.Count > 0);

        if (left is null)
            return false;

        switch (await context.TravelAsync(left, cancellationToken).ConfigureAwait(false))
        {
            case TravelOutcome.Arrived:
                attempt.FailedJourneys = 0;
                break;
            case TravelOutcome.NoPath:
                attempt.Visited.UnionWith(left);
                break;
            case TravelOutcome.Failed when ++attempt.FailedJourneys >= MostFailedJourneys:
                attempt.FailedJourneys = 0;
                attempt.Visited.UnionWith(left);
                break;
        }

        return true;
    }

    private async Task TalkAsync(BotContext context, QuestAttempt attempt, int npcId, Func<NpcReplyMark, bool> wanted, Func<CharacterState, bool> reached, CancellationToken cancellationToken)
    {
        var given = new HashSet<int>();
        var isMarked = false;

        int? Next(NpcDialog dialog)
        {
            if (given.Count >= MostReplies)
                return null;

            isMarked |= dialog.Marks.Any(wanted);

            // An NPC often offers the next quest as it ends one: taken there and then when it is wanted too.
            var reply = Reply(attempt, dialog, wanted, given, mark => mark.Type is NpcReplyMark.StartsQuest && mark.Ids.Any(id => IsTaken(context.State, id)));

            if (reply is { } next)
                given.Add(next);

            return reply;
        }

        attempt.Talks++;

        // Measured: an NPC refused twice in the second the character came in, and answered the third time.
        if (await context.TalkAsync(npcId, Next, cancellationToken).ConfigureAwait(false) is NpcTalkOutcome.Refused or NpcTalkOutcome.NoAnswer)
            await Task.Delay(_metDelay, context.Time, cancellationToken).ConfigureAwait(false);
        else if (!await context.WaitUntilAsync(reached, _metDelay, cancellationToken).ConfigureAwait(false) && !isMarked && attempt.Replies.Values.All(times => times > 0))
            attempt.Talks = MostTalks;
    }

    private bool IsTaken(CharacterState state, int questId)
    {
        return _settings.StartNew && _wanted.Contains(questId) && !_aside.ContainsKey(questId) && !state.Quests.ContainsKey(questId)
            && _quests.TryGetQuest(questId, out var quest) && IsWithinLevel(quest, state) && _planner.AutomationOf(quest) >= Least;
    }

    // The reply the server marks for what is sought; else one that does nothing but go on, the least given first: a branch not tried
    // may lie behind one given already. A reply that does something else, a price paid or a journey, is never given.
    private static int? Reply(QuestAttempt attempt, NpcDialog dialog, Func<NpcReplyMark, bool> wanted, HashSet<int> given, Func<NpcReplyMark, bool> chained)
    {
        if ((dialog.Marks.FirstOrDefault(wanted) ?? dialog.Marks.FirstOrDefault(chained)) is { } marked)
            return marked.ReplyId;

        var plain = dialog.Replies.Where(reply => !dialog.Marks.Any(mark => mark.ReplyId == reply)).ToList();

        foreach (var reply in plain)
            attempt.Replies.TryAdd((dialog.MessageId, reply), 0);

        plain.RemoveAll(given.Contains);

        if (plain.Count is 0 || attempt.Replies.Values.All(times => times > 0))
            return null;

        var next = plain.MinBy(reply => attempt.Replies[(dialog.MessageId, reply)]);

        attempt.Replies[(dialog.MessageId, next)]++;

        return next;
    }

    // Takes from the bank what the bags lack of an item: false when bags and bank do not hold it all.
    private async Task<bool> FetchAsync(BotContext context, int itemId, int count, CancellationToken cancellationToken)
    {
        var state = context.State;

        if (!_settings.UseBank || (context.Ledger.TryGet(state.Key.AccountId, out var known) && known.Items.GetValueOrDefault(itemId) + Carried(state, itemId) < count))
            return false;

        var useZaaps = _banking.UseZaapsOf(false, _settings.UseZaaps);

        if (await _bankings.TryAsync(context, "the bank", token => context.GoToBankerAsync(useZaaps, token), there => there is BankOutcome.Done, cancellationToken).ConfigureAwait(false) is not BankOutcome.Done
            || await context.OpenBankAsync(cancellationToken).ConfigureAwait(false) is not BankOutcome.Done)
        {
            return false;
        }

        foreach (var stack in context.State.Storage?.Stacks.Values.Where(stack => stack.ItemId == itemId).ToList() ?? [])
        {
            if (count - Carried(context.State, itemId) is > 0 and var lacking)
                await context.TakeFromStorageAsync(stack.Uid, lacking, cancellationToken).ConfigureAwait(false);
        }

        await Task.Delay(context.Delays.Display, context.Time, cancellationToken).ConfigureAwait(false);
        await context.LeaveBankAsync(cancellationToken).ConfigureAwait(false);

        return Carried(context.State, itemId) >= count;
    }

    private void Shut(int objectiveId, GameText reason)
    {
        _shut[objectiveId] = reason;
        _attempt = null;
    }

    private void SetAside(in Quest quest, string key)
    {
        _aside[quest.Id] = GameText.Of(QuestTexts.Text(key), NameOf(quest));
        _attempt = null;
        Publish(_doing);
    }

    private bool Over(CharacterState state, QuestGates gates)
    {
        // Of the quests chosen one by one, each left untouched says why; a zone's would be too many.
        foreach (var id in _settings.Quests)
        {
            if (_aside.ContainsKey(id) || state.Quests.ContainsKey(id) || state.FinishedQuests.Contains(id) || _settings.Mode is not QuestMode.Chosen || !_quests.TryGetQuest(id, out var quest) || _planner.AutomationOf(quest) < Least)
                continue;

            if (gates.GateOf(quest) is { Access: QuestAccess.Waiting or QuestAccess.Closed } gate)
                _aside[id] = gate.Reason(quest, _quests);
        }

        Publish(GameText.Of(QuestTexts.Text(_settings.Mode is QuestMode.Almanax && _done is 0 && _aside.Count is 0 ? "DoingNoOffering" : "DoingOver")));

        return false;
    }

    private void Publish(GameText doing)
    {
        _doing = doing;
        _report = new ActivityReport
        {
            Doing = doing,
            Counts =
            [
                new ActivityCount(GameText.Counted(QuestTexts.Text("CountDoneOne"), QuestTexts.Text("CountDoneMany"), _done)),
                new ActivityCount(GameText.Counted(QuestTexts.Text("CountAsideOne"), QuestTexts.Text("CountAsideMany"), _aside.Count)),
            ],
            Warnings = [.. _aside.Values],
        };
    }
}
