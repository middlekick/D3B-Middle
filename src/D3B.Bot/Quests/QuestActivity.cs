using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Collections.Immutable;
using D3B.Bot.Activities;
using D3B.Bot.Auctions;
using D3B.Bot.Banks;
using D3B.Bot.Characters;
using D3B.Bot.Crafting;
using D3B.Bot.Dungeons;
using D3B.Bot.Fighting;
using D3B.Bot.Fights;
using D3B.Bot.Interactives;
using D3B.Bot.Inventory;
using D3B.Bot.Journal;
using D3B.Bot.Localization;
using D3B.Bot.Movement;
using D3B.Bot.Npcs;
using D3B.Bot.Runtime;
using D3B.Bot.Settings;
using D3B.Bot.Stocks;
using D3B.Data;
using D3B.Data.Quests;
using D3B.Data.World;
using D3B.Engine.Criteria;
using D3B.Engine.World;
using D3B.Network.Relay;
using D3B.Protocol.Game;

namespace D3B.Bot.Quests;

/// <summary>Does quests: the wanted notices, the Almanax's offering, or those of the categories chosen (D645, D646).</summary>
/// <remarks>
/// Each step does one thing for one objective of one quest: a journey, a talk, an element, a step of a hunt, which is a
/// <see cref="FightActivity"/> of its own for the one monster. Whether it met the objective is the server's word alone. What the bot
/// cannot do is set aside with its reason, said in the journal too. One quest is done at a time, to its end: the next is taken once
/// none under way can go on, and a quest it took that cannot is waited for, until the player does its step (D662).
/// </remarks>
public sealed partial class QuestActivity : BotActivity
{
    private const int MostFailedJourneys = 3;

    // A reply marked for the objective that met nothing is given once more, for what may have come late (D729).
    private const int MostVain = 2;
    private const int MostTalks = 4;
    private const int MostReplies = 12;
    private const int MostAsked = 3;
    private const int MostLost = 2;

    // The rank of a reply that is not given.
    private const int Never = 9;

    // More monsters than this for one name are a family, which lives everywhere.
    private const int MostAlike = 3;

    // More maps than this for the NPCs a text names say nothing of where it is met.
    private const int MostNamed = 6;

    private const int MostListed = 60;

    // The attacks on a quest's own monsters for one objective, several groups or a server that answers nothing included.
    private const int MostAttacks = 12;

    // The journeys a guide's page is worth for one step: past them, what it says of it is not what the bot can do.
    private const int MostGuided = 24;

    // How long a wait for the player lasts before the activity looks again: what he does ends it at once.
    private static readonly TimeSpan _helpDelay = TimeSpan.FromSeconds(10);

    // The server says an objective met in the millisecond of what met it, measured; this leaves it a slow answer.
    private static readonly TimeSpan _metDelay = TimeSpan.FromSeconds(2);

    private static readonly TimeSpan _restStep = TimeSpan.FromSeconds(10);

    private readonly QuestSettings _settings;
    private readonly GameWorld _world;
    private readonly GameTables _tables;
    private readonly BankingPreferences _banking;
    private readonly QuestCatalog _quests;
    private readonly QuestPlanner _planner;
    private readonly QuestBook _book;
    private readonly QuestGuide? _guide;
    private readonly CraftMeans? _means;
    private readonly AuctionBuyer _buyer;
    private readonly StockAllowance _allowance = new(StockUse.Quest);
    private readonly QuestReader? _reader;
    private readonly ConcurrentQueue<Action> _requests = [];
    private readonly Lazy<FrozenSet<int>> _doors;
    private readonly BusyWait _busy = new();
    private readonly RecoveryLadder _bankings = new();
    private readonly SortedDictionary<int, GameText> _aside = [];
    private readonly Dictionary<int, GameText> _shut = [];
    private readonly Dictionary<int, ImmutableArray<int>> _open = [];
    private readonly HashSet<int> _spent = [];
    private readonly Dictionary<int, int> _asked = [];
    private readonly HashSet<int> _followed = [];
    private readonly Dictionary<int, QuestProgress> _asideAt = [];
    private readonly Dictionary<int, Func<CharacterState, bool>> _until = [];
    private readonly HashSet<int> _passed = [];
    private readonly Dictionary<int, GuidePage?> _pages = [];
    private readonly Dictionary<int, int> _targets = [];
    private readonly HashSet<int> _loot = [];
    private HashSet<int> _wanted = [];
    private QuestGates? _gates;
    private QuestAttempt? _attempt;
    private GameText _doing = GameText.Of(QuestTexts.Text("DoingStart"));
    private volatile ActivityReport? _report;
    private volatile QuestAgenda _agenda = new();
    private ImmutableHashSet<int>? _before;
    private ImmutableArray<int> _next = [];
    private DungeonActivity? _delve;
    private int _banks;
    private RecentItems<JournalEntry>? _journal;
    private TimeProvider _time = TimeProvider.System;
    private int _target;
    private int _awaited;
    private bool _offered;
    private int _done;
    private CharacterState? _seen;
    private (QuestAttempt Attempt, DateTimeOffset Since)? _timed;

    /// <inheritdoc/>
    public override string Name => "Quests";

    /// <inheritdoc/>
    public override ActivityReport? Report => _report;

    /// <inheritdoc/>
    public override bool UsesTeleports => _settings.UseZaaps;

    /// <inheritdoc/>
    public override bool StaysInDungeon => _delve?.StaysInDungeon ?? false;

    /// <inheritdoc/>
    public override bool FightsItsFights => true;

    /// <inheritdoc/>
    public override ActivityStatistics? Statistics => new() { Banks = Volatile.Read(ref _banks) };

    /// <inheritdoc/>
    public override ChallengePlay Challenges => _settings.Challenges;

    /// <inheritdoc/>
    public override IReadOnlyList<int> ChosenChallenges => _settings.ChosenChallenges;

    /// <inheritdoc/>
    public override bool IgnoresSummons => _settings.IgnoreSummons;

    /// <inheritdoc/>
    public override PlacementChoice Placement => _settings.Placement;

    /// <inheritdoc/>
    public override int? DungeonInside => Volatile.Read(ref _delve)?.DungeonInside;

    /// <summary>Gets where the activity is, for the quests' page (D662).</summary>
    public QuestAgenda Agenda => _agenda;

    // A step with no lead at all would stop the quest half done: such a quest is taken only when the profile says so.
    private QuestAutomation Least => _settings.StartUnled ? QuestAutomation.Manual : QuestAutomation.Partial;

    private bool Waits => _settings is { WhenBlocked: QuestBlocking.Wait, Mode: not QuestMode.Almanax };

    /// <summary>Initializes a new instance of the <see cref="QuestActivity"/> class.</summary>
    /// <param name="settings">The profile's settings.</param>
    /// <param name="world">The pack's world.</param>
    /// <param name="tables">The pack's tables.</param>
    /// <param name="banking">The app's banking preferences.</param>
    /// <param name="book">What was learned of quests; null, the notices measured alone.</param>
    /// <param name="guide">Who reads the quests' guide; null for none.</param>
    /// <param name="means">What the host has to harvest, craft or buy an item with; null, the quests' items come from the bank and the fights alone.</param>
    public QuestActivity(QuestSettings settings, GameWorld world, GameTables tables, BankingPreferences? banking = null, QuestBook? book = null, QuestGuide? guide = null, CraftMeans? means = null)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(tables);

        _settings = settings;
        _world = world;
        _tables = tables;
        _banking = banking ?? new BankingPreferences();
        _quests = tables.Quests;
        _book = book ?? new QuestBook();
        _guide = settings.UseGuide ? guide : null;
        _reader = guide?.Reader;
        _means = means;
        _buyer = new AuctionBuyer(settings, tables);
        _planner = new QuestPlanner(_quests, world.Atlas, _book, tables.Dungeons) { UsesGuide = _guide is not null };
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

    // Those the owner's rules let the quests hand over (D750).
    private int Usable(BotContext context, int itemId)
    {
        return _allowance.Of(context, itemId, Carried(context.State, itemId));
    }

    private static GameTextValue NameOf(in Quest quest)
    {
        return GameTextValue.Named(quest.NameId);
    }

    /// <inheritdoc/>
    public override WorldPathRules JourneyRules(WorldPathRules rules, CharacterState state)
    {
        ArgumentNullException.ThrowIfNull(rules);

        // How far a quest went opens and closes ways, which only the quests' own tables tell (D727).
        return rules with { Facts = rules.Facts with { ObjectiveProgress = objective => _planner.ProgressOf(state, objective) } };
    }

    /// <inheritdoc/>
    public override async Task<bool> StepAsync(BotContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);

        _journal = context.Actor.Journal;
        _time = context.Time;
        _seen = context.State;
        Measure(context.State);

        while (_requests.TryDequeue(out var request))
            request();

        // The player has the character: whatever keeps it busy is his.
        if (_awaited > 0 && await WaitForPlayerAsync(context, cancellationToken).ConfigureAwait(false))
            return true;

        if (await _busy.WaitAsync(context, Failure, cancellationToken).ConfigureAwait(false) || context.State is not { MapId: not null } state)
            return true;

        _book.Hands.Follow(state, _quests, _time.GetUtcNow());

        // Those the character had already are not the activity's to wait for.
        if (_before is null && (state.Quests.Count > 0 || state.FinishedQuests.Count > 0))
            _before = [.. state.Quests.Keys];

        var gates = _gates = QuestGates.Of(_quests, _planner, _tables.Breeds, state, context.Time.GetUtcNow(), Least);

        _wanted = Wanted(state, gates);
        CountDone(context);

        // A dungeon entered is gone through to its door, though what the quest asked of it is done.
        if (_delve is { DungeonInside: not null })
        {
            if (_attempt is { ObjectiveId: > 0 } pursued && IsActive(state, pursued.QuestId, pursued.ObjectiveId) && _quests.TryGetQuest(pursued.QuestId, out var delved))
                await PursueAsync(context, delved, ObjectiveOf(delved, pursued.ObjectiveId), cancellationToken).ConfigureAwait(false);
            else
                await LeaveDungeonAsync(context, cancellationToken).ConfigureAwait(false);

            return true;
        }

        var toStart = Queue(state, gates);
        var blocked = Blocked(state);
        var started = blocked.Count(id => _before?.Contains(id) is not true);

        // One quest at a time, to its end (D662). Two come before it goes on: the other notices of the board it stands at, when the
        // profile takes them together, and what another quest under way opens, and would close once done (D648).
        if (_settings.TakeTogether && toStart.Find(quest => _book.Notices.TryGetValue(quest.Id, out var notice) && notice.MapId == state.MapId) is { Id: > 0 } here)
            await StartAsync(context, here, cancellationToken).ConfigureAwait(false);
        else if (toStart.Find(quest => gates.IsOnlyDuringAnother(quest)) is { Id: > 0 } during)
            await StartAsync(context, during, cancellationToken).ConfigureAwait(false);
        else if (Waits && started > 0)
            Await(blocked.First(id => _before?.Contains(id) is not true));
        else if (Current(state) is { Id: > 0 } current)
            await PursueAsync(context, current, cancellationToken).ConfigureAwait(false);
        else if (toStart is [var next, ..] && (Waits || started <= _settings.MostBlocked))
            await StartAsync(context, next, cancellationToken).ConfigureAwait(false);
        else if (_settings is { Mode: QuestMode.Almanax, StartNew: true } && !_offered)
            await AskOfferingAsync(context, cancellationToken).ConfigureAwait(false);
        else if (Waits && blocked.Count > 0)
            Await(blocked[0]);
        else
            return Over(state, gates, toStart.Count > 0);

        return true;
    }

    /// <summary>Asks the activity to try again a quest it set aside, once the player saw to what stopped it.</summary>
    /// <param name="questId">The quest.</param>
    public void Retry(int questId)
    {
        _requests.Enqueue(() => Reopen(questId));
    }

    /// <summary>Asks the activity to wait while the player does a step, which it learns by watching (D664).</summary>
    /// <param name="questId">The quest.</param>
    public void WaitFor(int questId)
    {
        _requests.Enqueue(() =>
        {
            _passed.Remove(questId);
            _book.Show(questId, _time.GetUtcNow());
            Await(questId);
        });
    }

    /// <summary>Asks the activity to leave a blocked quest as it is, and to go on to the others.</summary>
    /// <param name="questId">The quest.</param>
    public void Pass(int questId)
    {
        _requests.Enqueue(() =>
        {
            _passed.Add(questId);
            _book.Shown(questId);
            _awaited = _awaited == questId ? 0 : _awaited;
        });
    }

    /// <inheritdoc/>
    public override InterruptionResponse OnInterrupted(Interruption reason)
    {
        // What cut the step is no part of its time.
        _timed = null;
        _busy.Reset();

        _delve?.OnInterrupted(reason);

        return _attempt?.Inner?.OnInterrupted(reason) ?? InterruptionResponse.Resume;
    }

    /// <inheritdoc/>
    public override InterruptionResponse OnFightOver(FightEnd? ending, InterruptionResponse response)
    {
        if (ending is { } end)
            _loot.UnionWith(end.Items.Keys);

        var delve = _delve;

        delve?.OnFightOver(ending, response);

        if (_attempt is not { } attempt || (delve is null && attempt.Inner is null))
            return response;

        // What gets an item judges its own fights: lost ones make it try another way (D705).
        if (delve is null && attempt.Supply is { } supply)
        {
            supply.OnFightOver(ending, response);

            return InterruptionResponse.Resume;
        }

        // The hunt regains its life after a loss; lost twice, its quest is set aside rather than the activity ended.
        attempt.Hunt?.OnFightOver(ending, response);

        if (ending is { Outcome: FightOutcome.Lost })
        {
            // A dungeon left after a loss is entered again from its door: what is known of the run is gone with it.
            Volatile.Write(ref _delve, null);

            if (++attempt.Lost >= MostLost && _quests.TryGetQuest(attempt.QuestId, out var quest))
                Shut(attempt.ObjectiveId, GameText.Of(QuestTexts.Text("AsideLost"), NameOf(quest)));
        }
        else if (ending is { Outcome: FightOutcome.Won } && delve is null)
        {
            attempt.Lost = 0;
        }

        return InterruptionResponse.Resume;
    }

    /// <inheritdoc/>
    public override Task RecoverAsync(BotContext context, Interruption reason, CancellationToken cancellationToken)
    {
        return _attempt?.Inner?.RecoverAsync(context, reason, cancellationToken) ?? base.RecoverAsync(context, reason, cancellationToken);
    }

    /// <inheritdoc/>
    public override void Restart()
    {
        _busy.Reset();
        _bankings.Reset();
        _attempt = null;
        Volatile.Write(ref _delve, null);
    }

    /// <inheritdoc/>
    public override bool IsFull(CharacterState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        // The way out of a dungeon is its end: a full character goes on to it, as a dungeon's own run does.
        // What is brought together for a craft weighs until it is made, and is no loot to bank.
        return DungeonInside is null && _attempt?.Supply is null && state.MaxWeight > 0 && state.Weight * 100L >= (long)_banking.FullAt * state.MaxWeight;
    }

    /// <inheritdoc/>
    public override bool Deposits(InventoryItem stack)
    {
        ArgumentNullException.ThrowIfNull(stack);

        // The quests' own objects are of types the bank refuses; what an objective asks for stays in the bags.
        return _loot.Contains(stack.ItemId) && _tables.Items.IsDeposited(stack.ItemId) && !_tables.Items.IsEquipment(stack.ItemId) && !IsAskedFor(stack.ItemId);
    }

    /// <inheritdoc/>
    public override bool Keeps(InventoryItem stack)
    {
        ArgumentNullException.ThrowIfNull(stack);

        return _delve?.Keeps(stack) ?? false;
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

        _banks++;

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
        foreach (var id in _aside.Keys.Where(id => MovedOn(state, id)).ToList())
            Reopen(id);
    }

    // Whether what stopped a quest is over: its step or its objectives changed, or what was missing is there.
    private bool MovedOn(CharacterState state, int questId)
    {
        if (!state.Quests.TryGetValue(questId, out var progress))
            return state.FinishedQuests.Contains(questId);

        return (!_asideAt.TryAdd(questId, progress) && (_asideAt[questId].StepId != progress.StepId || !_asideAt[questId].Objectives.SequenceEqual(progress.Objectives)))
            || progress.Objectives.Any(objective => _until.TryGetValue(objective, out var isThere) && isThere(state));
    }

    private void Reopen(int questId)
    {
        _aside.Remove(questId);
        _asideAt.Remove(questId);
        _passed.Remove(questId);
        _asked.Remove(questId);
        _awaited = _awaited == questId ? 0 : _awaited;

        if (_attempt?.QuestId == questId)
            _attempt = null;

        if (!_quests.TryGetQuest(questId, out var quest))
            return;

        foreach (var objective in _quests.ObjectivesOf(quest))
        {
            _shut.Remove(objective.Id);
            _spent.Remove(objective.Id);
            _until.Remove(objective.Id);
        }
    }

    // The quests under way that wait for the player, those he passed over aside.
    private List<int> Blocked(CharacterState state)
    {
        return [.. _aside.Keys.Where(id => _wanted.Contains(id) && state.Quests.ContainsKey(id) && !_passed.Contains(id))];
    }

    private void Await(int questId)
    {
        _timed = null;
        _awaited = questId;
        Publish(WaitReason(questId));
    }

    private GameText WaitReason(int questId)
    {
        return _aside.TryGetValue(questId, out var reason) ? reason : GameText.Of(QuestTexts.Text("DoingWait"), _quests.TryGetQuest(questId, out var quest) ? NameOf(quest) : GameTextValue.Number(questId));
    }

    // Leaves the character to the player until the quest moves on: false once it did, or he asked for something else.
    private async Task<bool> WaitForPlayerAsync(BotContext context, CancellationToken cancellationToken)
    {
        var awaited = _awaited;

        bool IsOver(CharacterState state)
        {
            return MovedOn(state, awaited) || !(state.Quests.ContainsKey(awaited) || state.FinishedQuests.Contains(awaited)) || !_requests.IsEmpty;
        }

        Publish(WaitReason(awaited));

        if (!await context.WaitUntilAsync(IsOver, _helpDelay, cancellationToken).ConfigureAwait(false))
            return true;

        if (_requests.IsEmpty)
        {
            _book.Shown(awaited);
            Reopen(awaited);
        }

        return false;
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

    // The quests to take, in order: each chosen one behind those it asks for, the chain begun first until it is done (D662).
    private List<Quest> Queue(CharacterState state, QuestGates gates)
    {
        _targets.Clear();
        _next = [];

        if (!_settings.StartNew || _settings.Mode is QuestMode.Almanax)
            return [];

        var targets = new List<(Quest Quest, QuestGate Gate)>();

        foreach (var quest in _quests.Quests.Span)
        {
            if (_settings.Includes(quest) && IsLeft(state, quest) && gates.GateOf(quest) is { Access: not QuestAccess.Closed } gate && !gate.First.Any(_aside.ContainsKey))
                targets.Add((quest, gate));
        }

        // What the bot cannot answer, an alignment for one, is tried last: the NPC or the board says no.
        var ordered = targets.OrderBy(target => target.Quest.Id != _target)
            .ThenBy(target => target.Gate.Access is QuestAccess.Unsure)
            .ThenBy(target => _planner.AsksForAnother(target.Quest))
            .ThenBy(target => target.Quest.CategoryId)
            .ThenBy(target => target.Quest.Level)
            .ThenBy(target => target.Quest.Id);
        var queue = new List<Quest>();

        foreach (var (quest, gate) in ordered)
        {
            foreach (var id in gate.First.Append(quest.Id))
            {
                if (_quests.TryGetQuest(id, out var step) && IsLeft(state, step) && _targets.TryAdd(id, quest.Id))
                    queue.Add(step);
            }
        }

        _next = [.. queue.Take(MostListed).Select(quest => quest.Id)];

        return queue.FindAll(quest => gates.GateOf(quest).Access is QuestAccess.Open or QuestAccess.Unsure);
    }

    private bool IsLeft(CharacterState state, in Quest quest)
    {
        return IsWithinLevel(quest, state) && !_aside.ContainsKey(quest.Id) && !state.Quests.ContainsKey(quest.Id) && !state.FinishedQuests.Contains(quest.Id) && _planner.AutomationOf(quest) >= Least;
    }

    // Of several starts, the one the criterion allows this character.
    private QuestStart StartOf(in Quest quest)
    {
        return _gates?.GateOf(quest).Start ?? default;
    }

    private QuestAttempt AttemptAt(int questId, int objectiveId)
    {
        if (_attempt is not { } attempt || attempt.QuestId != questId || attempt.ObjectiveId != objectiveId)
        {
            _attempt = attempt = new QuestAttempt(questId, objectiveId);
            _timed = objectiveId > 0 ? (attempt, _time.GetUtcNow()) : null;

            // A dungeon not entered yet was the last objective's.
            if (_delve is { DungeonInside: null })
                Volatile.Write(ref _delve, null);
        }

        return attempt;
    }

    private async Task StartAsync(BotContext context, Quest quest, CancellationToken cancellationToken)
    {
        var attempt = AttemptAt(quest.Id, 0);

        attempt.Guided ??= [];
        _target = _targets.GetValueOrDefault(quest.Id, quest.Id);

        attempt.Lead ??= _reader is not null && await PageOfAsync(quest, cancellationToken).ConfigureAwait(false) is { } told ? _reader.LeadOf(quest, 0, told, _planner.PositionOf) : null;

        // A quest whose steps the guide alone places is taken once its page was read, and leads somewhere (D663).
        if (_planner.NeedsGuide(quest) && attempt.Guided.Count is 0)
        {
            attempt.Guided = await ReadStartAsync(quest, attempt, cancellationToken).ConfigureAwait(false);

            if (attempt.Guided.Count is 0 && !_settings.StartUnled)
            {
                SetAside(quest, "AsideNoGuide");

                return;
            }
        }

        Publish(GameText.Of(QuestTexts.Text("DoingTake"), NameOf(quest)));

        if (_book.Notices.TryGetValue(quest.Id, out var notice))
        {
            if (context.State.MapId == notice.MapId)
                await TakeNoticeAsync(context, quest, notice, cancellationToken).ConfigureAwait(false);
            else if (!await GoAsync(context, attempt, [new HashSet<long> { notice.MapId }], cancellationToken).ConfigureAwait(false))
                SetAside(quest, "AsideUnreachable");

            return;
        }

        var start = StartOf(quest);

        if (start.NpcId <= 0)
        {
            await SeekStartAsync(context, attempt, quest, cancellationToken).ConfigureAwait(false);

            return;
        }

        if (!context.State.Npcs.Values.Any(npc => npc.NpcId == start.NpcId))
        {
            if (!await GoAsync(context, attempt, [new HashSet<long> { start.MapId }], cancellationToken).ConfigureAwait(false))
                SetAside(quest, "AsideNoNpc");

            return;
        }

        await TalkAsync(context, attempt, start.NpcId, mark => mark.Type is NpcReplyMark.StartsQuest && mark.Ids.Contains(quest.Id), state => state.Quests.ContainsKey(quest.Id), cancellationToken).ConfigureAwait(false);

        if (attempt.Talks >= MostTalks && !context.State.Quests.ContainsKey(quest.Id))
            SetAside(quest, QuestGate.KeyOf(_quests.CriterionOf(quest.Id), "AsideNotOffered"));
    }

    // The game's tables name no one who starts it: the guide's first position is where, and whoever stands there is asked.
    private async Task SeekStartAsync(BotContext context, QuestAttempt attempt, Quest quest, CancellationToken cancellationToken)
    {
        var places = attempt.Guided!;
        var state = context.State;

        if (state.MapId is { } mapId && places.Any(maps => maps.Contains(mapId)) && NextNpc(state, attempt, mapId) is { } npc)
        {
            await TalkAsync(context, attempt, npc.NpcId, mark => mark.Type is NpcReplyMark.StartsQuest && mark.Ids.Contains(quest.Id), now => now.Quests.ContainsKey(quest.Id), cancellationToken).ConfigureAwait(false);

            return;
        }

        if (!await GoAsync(context, attempt, places, cancellationToken).ConfigureAwait(false))
            SetAside(quest, "AsideNoNpc");
    }

    // Those the lesson or the guide names first; then as the server numbers a map's NPCs, downwards: the jailers measured are their map's first.
    private static MapNpc? NextNpc(CharacterState state, QuestAttempt attempt, long mapId, bool isNamed = false)
    {
        return state.Npcs.Values
            .Where(npc => !isNamed || npc.NpcId == attempt.Lesson?.NpcId || attempt.Named.Contains(npc.NpcId))
            .OrderByDescending(npc => npc.NpcId == attempt.Lesson?.NpcId)
            .ThenByDescending(npc => attempt.Named.Contains(npc.NpcId))
            .ThenByDescending(npc => npc.ActorId)
            .FirstOrDefault(npc => attempt.Met.Add((mapId, npc.ActorId)));
    }

    // Where a quest starts is its page's first position.
    private async Task<IReadOnlyList<IReadOnlySet<long>>> ReadStartAsync(Quest quest, QuestAttempt attempt, CancellationToken cancellationToken)
    {
        if (await PageOfAsync(quest, cancellationToken).ConfigureAwait(false) is not { } page)
            return [];

        attempt.Page = page;
        attempt.Named = page.Stops.SelectMany(stop => stop.Npcs).ToHashSet();

        return _planner.PlacesOf(page.Stops.Take(1));
    }

    // Read once a quest, as it is begun or gone on with: every step has its sentence there (D677).
    private async Task<GuidePage?> PageOfAsync(Quest quest, CancellationToken cancellationToken)
    {
        if (_guide is null || quest.CategoryId is QuestCategory.Almanax or QuestCategory.Wanted)
            return null;

        if (!_pages.TryGetValue(quest.Id, out var page))
        {
            Publish(GameText.Of(QuestTexts.Text("DoingGuide"), NameOf(quest)));
            _pages[quest.Id] = page = await _guide.FindAsync(quest, cancellationToken).ConfigureAwait(false);
        }

        return page;
    }

    // Before anything is tried for an objective: what its words and its page's sentence say, and where that leads (D677).
    private async Task ReadLeadAsync(Quest quest, QuestObjective objective, QuestAttempt attempt, IReadOnlyList<IReadOnlySet<long>> places, CancellationToken cancellationToken)
    {
        if (attempt.Guided is not null)
            return;

        attempt.Guided = [];
        attempt.Page = await PageOfAsync(quest, cancellationToken).ConfigureAwait(false);
        attempt.Sure.UnionWith(places.SelectMany(maps => maps));

        if (_reader is null)
            return;

        attempt.Lead = _reader.LeadOf(quest, objective.Id, attempt.Page, _planner.PositionOf);
        attempt.Named = attempt.Lead.Npcs.ToHashSet();

        var (own, others) = _planner.PlacesOf(attempt.Lead);
        var named = objective.Kind is QuestObjectiveKind.Free && own.Count + places.Count is 0 ? attempt.Named.SelectMany(npc => _quests.MapsOfNpc(npc)).ToHashSet() : [];

        attempt.Guided = [.. own, .. others, .. named.Count is > 0 and <= MostNamed ? [named] : Array.Empty<IReadOnlySet<long>>()];
        attempt.Sure.UnionWith(own.SelectMany(maps => maps));
        attempt.Sure.UnionWith(named);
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

        attempt.Guided ??= [];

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

        // An objective tried before its time is tried again once the quest went on; one hunted for long is not (D680).
        if (_open.TryGetValue(quest.Id, out var before) && before.Any(id => !progress.Objectives.Contains(id)))
        {
            foreach (var id in progress.Objectives)
            {
                if (!_spent.Contains(id))
                    _shut.Remove(id);
            }

            // Who was talked to in vain has something else to say now.
            if (_attempt is { Inner: null, IsHunted: false })
                _attempt = null;
        }

        _open[quest.Id] = [.. progress.Objectives];

        // What was begun is ended; then what is to be done where the character stands comes before a journey.
        foreach (var id in progress.Objectives.OrderByDescending(id => _attempt?.ObjectiveId == id).ThenByDescending(id => IsHere(context.State, ObjectiveOf(quest, id))))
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

        PutAside(quest.Id, reason);
    }

    private static bool IsHere(CharacterState state, QuestObjective objective)
    {
        return objective.MapId > 0 ? objective.MapId == state.MapId : objective.IsTalk && state.Npcs.Values.Any(npc => npc.NpcId == objective.Target);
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
        var near = _planner.NearOf(quest, objective);
        var prey = QuestPlanner.PreyOf(quest, objective);

        attempt.Lesson ??= _book.LessonOf(objective.Id);
        attempt.Origin ??= context.State.MapId;

        if (await ReplayAsync(context, quest, attempt, cancellationToken).ConfigureAwait(false))
            return;

        await ReadLeadAsync(quest, objective, attempt, places, cancellationToken).ConfigureAwait(false);

        // A room of the quest's own, which no way leads back to, is looked in before it is left.
        if (attempt.Origin is { } origin && !_world.Graph.Contains(origin))
            attempt.Rooms.Add(origin);

        attempt.Sure.UnionWith(attempt.Rooms);
        places = [.. attempt.Rooms.Count > 0 ? [attempt.Rooms] : Array.Empty<IReadOnlySet<long>>(), .. places, .. attempt.Guided ?? [], .. near];

        // Its own monster stands there, or whoever sends it does.
        if (objective.IsFight)
            attempt.Sure.UnionWith(near.SelectMany(maps => maps));

        if (prey > 0)
        {
            await HuntAsync(context, quest, objective, attempt, prey, places, cancellationToken).ConfigureAwait(false);
        }
        else if (objective.IsTalk && objective.Kind is not QuestObjectiveKind.BringSouls)
        {
            await MeetAsync(context, quest, objective, attempt, places, cancellationToken).ConfigureAwait(false);
        }
        else if (objective.Kind is QuestObjectiveKind.DiscoverMap or QuestObjectiveKind.DiscoverSubArea)
        {
            await DiscoverAsync(context, quest, objective, attempt, places, cancellationToken).ConfigureAwait(false);
        }
        else if (objective.Kind is QuestObjectiveKind.Free or QuestObjectiveKind.Escort)
        {
            await TryPlaceAsync(context, quest, objective, attempt, places, cancellationToken).ConfigureAwait(false);
        }
        else if (objective.Kind is QuestObjectiveKind.Craft && _means is not null)
        {
            await CraftAsync(context, quest, objective, attempt, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            Shut(objective.Id, ManualReason(quest, objective));
        }
    }

    // Does again what the player did for the step, one act at a time (D705): true while some is left. An act that cannot be done, its
    // NPC gone or its map out of reach, is passed over: the step's usual leads come after.
    private async Task<bool> ReplayAsync(BotContext context, Quest quest, QuestAttempt attempt, CancellationToken cancellationToken)
    {
        if (attempt.Lesson is not { Acts: { IsEmpty: false } acts } || attempt.Replayed >= acts.Length)
            return false;

        var act = acts[attempt.Replayed];
        var state = context.State;

        Publish(GameText.Of(QuestTexts.Text("DoingReplay"), NameOf(quest), GameTextValue.Number(attempt.Replayed + 1), GameTextValue.Number(acts.Length)));

        if (state.MapId != act.MapId)
        {
            if (await context.TravelAsync(new HashSet<long> { act.MapId }, cancellationToken).ConfigureAwait(false) is TravelOutcome.Arrived)
                attempt.FailedJourneys = 0;
            else if (!_world.Graph.Contains(act.MapId) || ++attempt.FailedJourneys >= MostFailedJourneys)
                (attempt.Replayed, attempt.FailedJourneys) = (attempt.Replayed + 1, 0);

            return true;
        }

        attempt.Replayed++;

        if (act.ElementId > 0 && state.Elements.TryGetValue(act.ElementId, out var element) && element.EnabledSkills is [var skill, ..])
        {
            await context.UseAsync(act.ElementId, skill.SkillId, cancellationToken).ConfigureAwait(false);
        }
        else if (act.NpcId > 0 && state.Npcs.Values.Any(npc => npc.NpcId == act.NpcId))
        {
            var given = 0;

            await context.TalkAsync(act.NpcId, dialog => given < act.Replies.Length && dialog.Replies.Contains(act.Replies[given]) ? act.Replies[given++] : null, cancellationToken).ConfigureAwait(false);
        }
        else if (act.ItemId > 0 && state.Inventory.Values.FirstOrDefault(stack => stack.ItemId == act.ItemId && !stack.IsWorn) is { } used)
        {
            await context.UseObjectAsync(used.Uid, cancellationToken).ConfigureAwait(false);
        }

        await CloseUseAsync(context, quest, attempt.ObjectiveId, cancellationToken).ConfigureAwait(false);

        return true;
    }

    // Crafts what the objective names, in the workshop of its map when it names one (D705).
    private async Task CraftAsync(BotContext context, Quest quest, QuestObjective objective, QuestAttempt attempt, CancellationToken cancellationToken)
    {
        if (await SupplyAsync(context, quest, attempt, objective.Target, Math.Max(1, objective.Count), objective.MapId, cancellationToken).ConfigureAwait(false)
            || await IsMetAsync(context, quest, objective, cancellationToken).ConfigureAwait(false))
        {
            return;
        }

        Shut(objective.Id, GameText.Of(QuestTexts.Text("AsideNotCrafted"), NameOf(quest), GameTextValue.Item(objective.Target)));
    }

    // Has an item, or crafts it when a craft is what is asked: true while it goes on (D705). What kept it from being is noted in the journal.
    private async Task<bool> SupplyAsync(BotContext context, Quest quest, QuestAttempt attempt, int itemId, int amount, long? workshop, CancellationToken cancellationToken)
    {
        if (_means is null || attempt.Supplied.Contains(itemId))
            return false;

        if (attempt.Supply is not { } supply || attempt.SupplyItemId != itemId)
        {
            attempt.SupplyItemId = itemId;
            attempt.Supply = supply = new CraftActivity(
                new CraftSettings
                {
                    Items = [new ItemAmount(itemId, amount)],
                    UseBank = _settings.UseBank && !_tables.Recipes.LinesOf(itemId).IsEmpty,
                    BankProducts = false,
                    CraftIngredients = _settings.Supply,
                    Harvest = _settings.Supply,

                    // What drops the item itself is hunted by the quest, which knows its own drops.
                    Fight = workshop is not null,
                    GatherMinutes = _settings.HuntMinutes,
                    UseZaaps = _settings.UseZaaps,
                    AllowPurchases = _settings.AllowPurchases,
                    Budget = _settings.Budget,
                    MostShare = _settings.MostShare,
                    MostPrices = _settings.MostPrices,
                },
                _means,
                _buyer,
                workshop is null,
                _allowance)
            {
                Near = workshop is > 0 and var mapId ? new HashSet<long> { mapId } : new HashSet<long>(),
            };
        }

        Publish(GameText.Of(QuestTexts.Text(workshop is null ? "DoingSupply" : "DoingCraft"), NameOf(quest), GameTextValue.Item(itemId)));

        try
        {
            if (await supply.StepAsync(context, cancellationToken).ConfigureAwait(false))
                return true;
        }
        catch (ActivityException exception)
        {
            if (exception.Reason is { } reason)
                Note(reason);
        }

        attempt.Supply = null;
        attempt.Supplied.Add(itemId);

        foreach (var warning in supply.Left.Count > 0 && (workshop is not null || _settings.AllowPurchases) ? supply.Warnings : [])
            Note(warning);

        return false;
    }

    private GameText ManualReason(in Quest quest, in QuestObjective objective)
    {
        if (QuestPlanner.PreyOf(quest, objective) is > 0 and var prey)
            return GameText.Of(QuestTexts.Text("AsideNoLair"), NameOf(quest), GameTextValue.Named(_tables.Monsters.TryGetMonster(prey, out var monster) ? monster.NameId : 0));

        // Only a free text or a map to discover says in words what to do; the others are told by their kind.
        return objective.Kind is QuestObjectiveKind.Free or QuestObjectiveKind.DiscoverMap
            ? GameText.Of(QuestTexts.Text("AsideManual"), NameOf(quest), GameTextValue.Named(objective.Target))
            : GameText.Of(QuestTexts.Text($"Aside{(objective.Kind is QuestObjectiveKind.Craft or QuestObjectiveKind.BringSouls ? objective.Kind : QuestObjectiveKind.Free)}"), NameOf(quest));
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

    // Takes from the bank what the bags lack of an item: false when bags and bank do not hold it all.
    private async Task<bool> FetchAsync(BotContext context, int itemId, int count, CancellationToken cancellationToken)
    {
        var state = context.State;

        // Those the owner's rules hold back are not fetched (D750).
        if (_allowance.Of(context, itemId, int.MaxValue) < count)
            return false;

        if (!_settings.UseBank || (context.Ledger.TryGet(state.Key.AccountId, state.ServerId, out var known) && known.Items.GetValueOrDefault(itemId) + Carried(state, itemId) < count))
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

        if (_attempt is { } attempt && (attempt.IsHunted || attempt.Hunt is not null))
            _spent.Add(objectiveId);
        _attempt = null;
    }

    // A step met since the last one is measured, from the bot's first move for it; what the player took a hand in is not (D812).
    private void Measure(CharacterState state)
    {
        if (_timed is not { } timed || IsActive(state, timed.Attempt.QuestId, timed.Attempt.ObjectiveId))
            return;

        var progress = _planner.ProgressOf(state, timed.Attempt.ObjectiveId);

        // Between two steps the server shows none for a moment.
        if (progress is null)
            return;

        _timed = null;

        if (progress <= 0 || !_quests.TryGetQuest(timed.Attempt.QuestId, out var quest) || ObjectiveOf(quest, timed.Attempt.ObjectiveId) is not { Id: > 0 } objective)
            return;

        var now = _time.GetUtcNow();
        var took = now - timed.Since;
        var prey = QuestPlanner.PreyOf(quest, objective);

        // What is brought was looked for first, which is no step's usual time.
        if (objective.Kind is QuestObjectiveKind.Bring or QuestObjectiveKind.Show or QuestObjectiveKind.BringSouls)
            return;

        var (kind, count) = prey <= 0 ? (objective.Kind is QuestObjectiveKind.Craft ? QuestStepKind.Craft : objective.IsTalk ? QuestStepKind.Talk : QuestStepKind.Place, 1)
            : _planner.LairsOf(prey).Count is 0 && _planner.DungeonOf(prey) is { } id && _tables.Dungeons.TryGetDungeon(id, out var dungeon) ? (QuestStepKind.Room, Math.Max(1, (int)dungeon.RoomCount))
            : (QuestStepKind.Fight, objective.Kind is QuestObjectiveKind.BeatAtOnce ? 1 : Math.Max(1, objective.Detail));

        // The journey to the monsters is counted apart.
        if (prey > 0)
            took -= _book.Times.Of(QuestStepKind.Place).Usual;

        _book.Times.Note(new QuestTime(kind, Math.Max(1, (int)(took.TotalSeconds / count)), now));
    }

    private void SetAside(in Quest quest, string key)
    {
        PutAside(quest.Id, GameText.Of(QuestTexts.Text(key), NameOf(quest)));
        _attempt = null;
    }

    // Said in the journal as well: the card's list goes with the activity.
    private void PutAside(int questId, GameText reason)
    {
        _aside[questId] = reason;
        _asideAt.Remove(questId);
        _timed = null;

        if (_seen is { } state)
        {
            var left = state.Quests.TryGetValue(questId, out var progress) ? progress.Objectives : [];

            _book.Hands.Leave(new QuestHand(state.Key, state.Name, questId, left.FirstOrDefault(_shut.ContainsKey, left.FirstOrDefault()), reason, _time.GetUtcNow()));
        }

        Note(reason);
        PublishAgain();
    }

    private void Note(GameText text)
    {
        _journal?.Add(new ActivityNoteEntry(_time.GetUtcNow(), Name, text));
    }

    private bool Over(CharacterState state, QuestGates gates, bool isHeld)
    {
        // Of the quests chosen one by one, each left untouched says why; a zone's would be too many.
        foreach (var id in _settings.Quests)
        {
            if (_aside.ContainsKey(id) || state.Quests.ContainsKey(id) || state.FinishedQuests.Contains(id) || _settings.Mode is not QuestMode.Chosen || !_quests.TryGetQuest(id, out var quest) || _planner.AutomationOf(quest) < Least)
                continue;

            if (gates.GateOf(quest) is { Access: QuestAccess.Waiting or QuestAccess.Closed } gate)
                _aside[id] = gate.Reason(quest, _quests);
        }

        _attempt = null;
        Publish(GameText.Of(QuestTexts.Text(isHeld ? "DoingHeld" : _settings.Mode is QuestMode.Almanax && _done is 0 && _aside.Count is 0 ? "DoingNoOffering" : "DoingOver")));

        return false;
    }

    private void PublishAgain()
    {
        Publish(_doing);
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

        var questId = _awaited > 0 ? _awaited : _attempt?.QuestId ?? 0;

        _agenda = new QuestAgenda
        {
            QuestId = questId,
            ObjectiveId = _attempt?.ObjectiveId ?? 0,
            IsWaiting = _awaited > 0,
            Next = _next,
            Blocked = [.. _aside.Select(pair => new QuestBlock(pair.Key, pair.Value, _followed.Contains(pair.Key)))],
            Guide = _pages.GetValueOrDefault(questId),
        };
    }
}
