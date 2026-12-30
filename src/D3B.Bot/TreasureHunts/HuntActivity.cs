using System.Collections.Immutable;
using System.Globalization;
using D3B.Bot.Activities;
using D3B.Bot.Characters;
using D3B.Bot.Fights;
using D3B.Bot.Interactives;
using D3B.Bot.Inventory;
using D3B.Bot.Localization;
using D3B.Bot.Movement;
using D3B.Bot.Npcs;
using D3B.Bot.Runtime;
using D3B.Data;
using D3B.Data.TreasureHunts;
using D3B.Data.World;
using D3B.Protocol.Game;

namespace D3B.Bot.TreasureHunts;

/// <summary>Playing the classic treasure hunts: one is taken, each clue found on the maps' drawings and flagged, each stage dug, and the chest beaten (D661).</summary>
/// <remarks>
/// <para>
/// Each step is chosen from the hunt the server last said (<see cref="CharacterState.Hunt"/>), so a hunt the player began is gone on
/// with. A clue is sought on the maps straight ahead of the last flag (<see cref="HuntLines"/>): the first drawn with it, or one it
/// was found on before, is walked to and flagged. A Phorreur is no drawing: the maps ahead are walked one by one until it is there.
/// </para>
/// <para>
/// What the bot does not know it asks, saying what to find, which way and from where, and waits for the player's flag: a clue
/// whose graphics are not known, or found nowhere ahead. After a dig that failed it puts no flag of that stage any more, and digs
/// again only once the flags changed: a try is never spent twice on the same ones.
/// </para>
/// </remarks>
public sealed class HuntActivity : BotActivity
{
    /// <summary>The type of the chests a hunt gives, in the client's table: "Coffre".</summary>
    public const int ChestType = 172;

    private const int MostFailures = 3;

    // Tenths of a second a life point takes, when the server did not say: as measured in every capture (D153).
    private const int RegainPoll = 5;

    private static readonly TimeSpan _busyDelay = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan _regainStep = TimeSpan.FromSeconds(10);

    // The chest offers its use in the millisecond the quest starts, and a hunt comes in that of the use: measured.
    private static readonly TimeSpan _offerDelay = TimeSpan.FromSeconds(3);

    private readonly HuntSettings _settings;
    private readonly GameTables _tables;
    private readonly ClueBook _clues;
    private readonly HuntLines _lines;
    private readonly HuntOffice _office;
    private readonly BusyWait _busy = new();
    private readonly HashSet<int> _unusable = [];

    // The places ahead a Phorreur was sought on for the step under way, by their rank.
    private readonly HashSet<int> _passed = [];
    private readonly Queue<int> _chests = [];
    private ActivityReport? _report;
    private ImmutableDictionary<int, int>? _chestsBefore;
    private (int Stage, int Flags)? _sought;
    private (int Stage, int Flags)? _asked;
    private (int Stage, ImmutableArray<long> Flags)? _wrong;
    private bool _hunting;
    private bool _digging;
    private bool _won;
    private bool _questAsked;
    private int _failures;
    private int _done;
    private int _flags;
    private int _asks;
    private int _lost;

    /// <inheritdoc/>
    public override string Name => "Treasure hunt";

    /// <inheritdoc/>
    public override ActivityReport? Report => Volatile.Read(ref _report);

    /// <inheritdoc/>
    public override bool UsesTeleports => _settings.UseZaaps;

    /// <inheritdoc/>
    public override bool FightsItsFights => true;

    /// <inheritdoc/>
    public override bool IgnoresSummons => _settings.IgnoreSummons;

    /// <inheritdoc/>
    public override PlacementChoice Placement => _settings.Placement;

    /// <summary>Initializes a new instance of the <see cref="HuntActivity"/> class.</summary>
    /// <param name="settings">How many hunts, and how their chest is fought.</param>
    /// <param name="world">The world, whose maps' coordinates say what is ahead.</param>
    /// <param name="tables">The installed build's tables: the clues and the maps' drawings.</param>
    /// <param name="clues">Where clues were found before.</param>
    public HuntActivity(HuntSettings settings, GameWorld world, GameTables tables, ClueBook clues)
        : this(settings, world, tables, clues, HuntOffice.Measured)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="HuntActivity"/> class that takes its hunts elsewhere, such as in a test's world.</summary>
    /// <param name="settings">How many hunts, and how their chest is fought.</param>
    /// <param name="world">The world.</param>
    /// <param name="tables">The tables.</param>
    /// <param name="clues">Where clues were found before.</param>
    /// <param name="office">Where the hunts are taken.</param>
    internal HuntActivity(HuntSettings settings, GameWorld world, GameTables tables, ClueBook clues, HuntOffice office)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(tables);
        ArgumentNullException.ThrowIfNull(clues);

        _settings = settings;
        _tables = tables;
        _clues = clues;
        _lines = new HuntLines(world.Atlas);
        _office = office;
        Publish(GameText.Of(HuntTexts.Text("DoingStart")));
    }

    private static ActivityException Failure(string message, string key)
    {
        return new ActivityException(message, GameText.Of(HuntTexts.Text(key)));
    }

    private static ActivityException NoWay(long mapId)
    {
        return new ActivityException($"The journey to map {mapId} failed {MostFailures} times in a row.", GameText.Of(HuntTexts.Text("FailJourney"), GameTextValue.Map(mapId)));
    }

    private static bool Shows(CharacterState state, HuntStep step)
    {
        return state.Phorreurs.ContainsValue(step.Target);
    }

    // An arrow, as the game's own interface shows a step's direction, reads the same in every language.
    private static GameTextValue Arrow(int direction)
    {
        return GameTextValue.Of(direction switch
        {
            0 => "→",
            2 => "↓",
            4 => "←",
            6 => "↑",
            _ => "?",
        });
    }

    /// <inheritdoc/>
    public override async Task<bool> StepAsync(BotContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (await _busy.WaitAsync(context, Failure, cancellationToken).ConfigureAwait(false) || context.State is not { MapId: { } mapId, Cell: not null } state)
            return true;

        if (_chests.TryDequeue(out var chest))
        {
            await OpenAsync(context, chest, cancellationToken).ConfigureAwait(false);

            return true;
        }

        if (state.Hunt is not { } hunt)
        {
            if (_hunting)
            {
                SeeEnd(state);

                return true;
            }

            return (_settings.Hunts is 0 || _done < _settings.Hunts) && await TakeAsync(context, mapId, cancellationToken).ConfigureAwait(false);
        }

        if (hunt.Type is not TreasureHuntType.Classic)
            throw new ActivityException("The hunt under way is not a classic one.", GameText.Of(HuntTexts.Text("FailOtherHunt"))) { IsFinal = true };

        See(hunt);

        if (_wrong is { } wrong && (!hunt.IsFlagged || hunt.Flags.SequenceEqual(wrong.Flags)))
            await WaitForPlayerAsync(context, hunt, GameText.Of(HuntTexts.Text("AskWrong"), GameTextValue.Number(hunt.TriesLeft)), cancellationToken).ConfigureAwait(false);
        else if (hunt.IsFlagged)
            await DigAsync(context, hunt, mapId, cancellationToken).ConfigureAwait(false);
        else if (_asked is null && await SeekAsync(context, hunt, mapId, cancellationToken).ConfigureAwait(false))
            return true;
        else
            await WaitForPlayerAsync(context, hunt, Asking(hunt), cancellationToken).ConfigureAwait(false);

        return true;
    }

    /// <inheritdoc/>
    public override InterruptionResponse OnInterrupted(Interruption reason)
    {
        _busy.Reset();

        return InterruptionResponse.Resume;
    }

    /// <inheritdoc/>
    public override InterruptionResponse OnFightOver(FightEnd? ending, InterruptionResponse response)
    {
        // The chest's fight alone counts: a group that attacked on the way changes nothing of the hunt.
        if (_digging)
        {
            _digging = false;
            _won = ending is { Outcome: FightOutcome.Won };

            if (ending is { Outcome: FightOutcome.Lost })
                _lost++;
        }

        return response;
    }

    // What changed since the last step: a step flagged, by whomever, is no more sought nor asked for.
    private void See(TreasureHunt hunt)
    {
        _hunting = true;
        _questAsked = false;

        var at = (hunt.Stage, hunt.Flags.Length);

        if (_sought != at)
        {
            _sought = at;
            _passed.Clear();
            _failures = 0;
        }

        if (_asked != at)
            _asked = null;

        if (_wrong is { } wrong && wrong.Stage != hunt.Stage)
            _wrong = null;
    }

    private void SeeEnd(CharacterState state)
    {
        _hunting = false;
        _sought = null;
        _asked = null;
        _wrong = null;
        _failures = 0;

        if (!_won)
            throw Failure("The hunt ended before its chest was beaten.", "FailOver");

        _won = false;
        _done++;

        if (_settings.OpenChests && _chestsBefore is { } before)
        {
            foreach (var (uid, quantity) in ChestsOf(state))
            {
                if (quantity > before.GetValueOrDefault(uid))
                    _chests.Enqueue(uid);
            }
        }

        _chestsBefore = null;
        Publish(GameText.Of(HuntTexts.Text("DoingStart")));
    }

    private ImmutableDictionary<int, int> ChestsOf(CharacterState state)
    {
        return state.Inventory.Values
            .Where(stack => _tables.Items.TryGetItem(stack.ItemId, out var item) && item.TypeId is ChestType)
            .ToImmutableDictionary(stack => stack.Uid, stack => stack.Quantity);
    }

    private async Task OpenAsync(BotContext context, int uid, CancellationToken cancellationToken)
    {
        if (!context.State.Inventory.TryGetValue(uid, out var chest))
            return;

        Publish(GameText.Of(HuntTexts.Text("DoingOpen"), GameTextValue.Item(chest.ItemId)));
        await Task.Delay(context.Delays.Display, context.Time, cancellationToken).ConfigureAwait(false);

        // One that does not open stays in the bags, where the player sees it.
        await context.UseObjectsAsync(uid, 1, cancellationToken).ConfigureAwait(false);
    }

    // False once no hunt can be taken, the profile's others done.
    private async Task<bool> TakeAsync(BotContext context, long mapId, CancellationToken cancellationToken)
    {
        if (mapId != _office.MapId)
        {
            Publish(GameText.Of(HuntTexts.Text("DoingOffice")));

            if (!await GoAsync(context, ImmutableHashSet.Create(_office.MapId), null, cancellationToken).ConfigureAwait(false))
                throw NoWay(_office.MapId);

            return true;
        }

        Publish(GameText.Of(HuntTexts.Text("DoingTake")));

        if (Offers(context.State))
        {
            await context.UseAsync(_office.ElementId, _office.SkillId, cancellationToken).ConfigureAwait(false);

            if (!await context.WaitUntilAsync(state => state.Hunt is not null, _offerDelay, cancellationToken).ConfigureAwait(false))
                Unanswered("The Treasure Chest gave no hunt.");

            return true;
        }

        if (!_questAsked)
        {
            // Asked once a hunt: the quest is a day's, and the NPC offers it no more once it is done.
            _questAsked = true;

            var left = _office.Replies.ToHashSet();

            await context.TalkAsync(_office.NpcId, dialog => dialog.Replies.Where(left.Remove).Select(reply => (int?)reply).FirstOrDefault(), cancellationToken).ConfigureAwait(false);
            await context.WaitUntilAsync(Offers, _offerDelay, cancellationToken).ConfigureAwait(false);

            return true;
        }

        return _done > 0
            ? false
            : throw new ActivityException("The Treasure Chest offers no hunt, nor its NPC the daily quest.", GameText.Of(HuntTexts.Text("FailNoHunt"))) { IsFinal = true };
    }

    private bool Offers(CharacterState state)
    {
        return state.Elements.TryGetValue(_office.ElementId, out var element) && element.TryGetEnabled(_office.SkillId, out _);
    }

    // Finds the step's map and flags it; false when the player is to find it.
    private async Task<bool> SeekAsync(BotContext context, TreasureHunt hunt, long mapId, CancellationToken cancellationToken)
    {
        if (hunt.Next is not { } step)
            return false;

        var ahead = _lines.Ahead(hunt.From, step.Direction);

        switch (step.Kind)
        {
            case HuntStepKind.Clue:
                var found = ahead.Select(maps => maps.Where(map => ClueDrawings.IsOn(_tables.Drawings, map, step.Target) || _clues.IsOn(step.Target, map)).ToImmutableHashSet()).FirstOrDefault(maps => !maps.IsEmpty);

                if (found is null)
                    return false;

                if (found.Contains(mapId))
                {
                    await FlagAsync(context, hunt, cancellationToken).ConfigureAwait(false);

                    return true;
                }

                Publish(GameText.Of(HuntTexts.Text("DoingClue"), GameTextValue.Number(hunt.Stage + 1), GameTextValue.Number(hunt.StageCount), NameOf(step.Target), Arrow(step.Direction), GameTextValue.Map(found.First())));

                return await GoAsync(context, found, null, cancellationToken).ConfigureAwait(false);
            case HuntStepKind.Phorreur:
                var here = Array.FindIndex(ahead, maps => maps.Contains(mapId));

                if (here >= 0 && Shows(context.State, step))
                {
                    await FlagAsync(context, hunt, cancellationToken).ConfigureAwait(false);

                    return true;
                }

                if (here >= 0)
                    _passed.Add(here);

                var next = Enumerable.Range(0, ahead.Length).FirstOrDefault(place => !_passed.Contains(place), -1);

                if (next < 0)
                    return false;

                Publish(GameText.Of(HuntTexts.Text("DoingPhorreur"), GameTextValue.Number(hunt.Stage + 1), GameTextValue.Number(hunt.StageCount), Arrow(step.Direction), GameTextValue.Map(hunt.From)));

                // A map no way leads to is passed over: the Phorreur may stand on one further.
                if (!await GoAsync(context, ahead[next], state => Shows(state, step), cancellationToken).ConfigureAwait(false))
                {
                    _passed.Add(next);
                    _failures = 0;
                }

                return true;
            default:
                return false;
        }
    }

    private async Task FlagAsync(BotContext context, TreasureHunt hunt, CancellationToken cancellationToken)
    {
        await Task.Delay(context.Delays.Display, context.Time, cancellationToken).ConfigureAwait(false);
        await context.SendAsync(new TreasureHuntFlagRequest { Type = hunt.Type, Step = hunt.Flags.Length }, cancellationToken).ConfigureAwait(false);

        if (await context.WaitUntilAsync(state => state.Hunt is not { } now || now.Stage != hunt.Stage || now.Flags.Length > hunt.Flags.Length, context.Delays.Answer, cancellationToken).ConfigureAwait(false))
            _flags++;
        else
            Unanswered("The server did not answer the flag.");
    }

    private async Task DigAsync(BotContext context, TreasureHunt hunt, long mapId, CancellationToken cancellationToken)
    {
        if (mapId != hunt.From)
        {
            Publish(GameText.Of(HuntTexts.Text("DoingDig"), GameTextValue.Number(hunt.Stage + 1), GameTextValue.Number(hunt.StageCount), GameTextValue.Map(hunt.From)));

            if (!await GoAsync(context, ImmutableHashSet.Create(hunt.From), null, cancellationToken).ConfigureAwait(false))
                throw NoWay(hunt.From);

            return;
        }

        if (hunt.IsAtChest)
        {
            if (await HealAsync(context, cancellationToken).ConfigureAwait(false))
                return;

            _won = false;
            _digging = true;
            _chestsBefore = ChestsOf(context.State);
        }

        await Task.Delay(context.Delays.Display, context.Time, cancellationToken).ConfigureAwait(false);
        await context.SendAsync(new TreasureHuntDigRequest { Type = hunt.Type }, cancellationToken).ConfigureAwait(false);

        // The chest's fight cuts the step here, and the next one reads what it left of the hunt.
        if (!await context.WaitUntilAsync(state => state.Hunt is not { } now || now.Stage != hunt.Stage || now.TriesLeft != hunt.TriesLeft, context.Delays.Answer, cancellationToken).ConfigureAwait(false))
            Unanswered("The server did not answer the dig.");
        else if (!hunt.IsAtChest && context.State.Hunt is { } after && after.Stage == hunt.Stage)
            _wrong = (hunt.Stage, hunt.Flags);
    }

    // True while the character eats or regenerates before the chest's fight, as before a dungeon's rooms (D153, D156).
    private async Task<bool> HealAsync(BotContext context, CancellationToken cancellationToken)
    {
        var state = context.State;

        if (context.Life is not { } life || state.MaxLife is not { } most || most <= 0)
            return false;

        var share = (((long)_settings.LifeShare * most) + 99) / 100;

        if (life >= share)
            return false;

        if (Food.StackToEat(state, _settings.Food, _tables.Items, _unusable) is { } food)
        {
            Publish(GameText.Of(HuntTexts.Text("DoingEat"), GameTextValue.Item(food.ItemId)));

            if (await context.UseObjectsAsync(food.Uid, food.Quantity, cancellationToken).ConfigureAwait(false) is not ObjectUseOutcome.Used)
                _unusable.Add(food.Uid);

            await Task.Delay(context.Delays.Display, context.Time, cancellationToken).ConfigureAwait(false);

            return true;
        }

        var point = TimeSpan.FromMilliseconds(100 * (state.LifeRegenInterval ?? RegainPoll));
        var regenerating = TimeSpan.FromTicks(point.Ticks * (share - life));

        Publish(GameText.Of(HuntTexts.Text("DoingRegenerate"), GameTextValue.Number((long)Math.Ceiling(regenerating.TotalSeconds))));
        await context.WaitUntilAsync(_ => false, regenerating < _regainStep ? regenerating : _regainStep, cancellationToken).ConfigureAwait(false);

        return true;
    }

    // False once the journey failed several times in a row.
    private async Task<bool> GoAsync(BotContext context, IReadOnlySet<long> maps, Func<CharacterState, bool>? stopAt, CancellationToken cancellationToken)
    {
        switch (await context.TravelAsync(maps, stopAt, _settings.UseZaaps, cancellationToken).ConfigureAwait(false))
        {
            case TravelOutcome.Arrived:
                _failures = 0;

                return true;
            case TravelOutcome.Busy:
                await context.WaitUntilAsync(state => !state.IsBusy, _busyDelay, cancellationToken).ConfigureAwait(false);

                return true;
            default:
                return ++_failures < MostFailures;
        }
    }

    private async Task WaitForPlayerAsync(BotContext context, TreasureHunt hunt, GameText asking, CancellationToken cancellationToken)
    {
        var at = (hunt.Stage, hunt.Flags.Length);

        if (_asked != at)
        {
            _asked = at;

            if (_wrong is null)
                _asks++;
        }

        Publish(asking);
        await context.WaitUntilAsync(state => state.Hunt is not { } now || now.Stage != hunt.Stage || !now.Flags.SequenceEqual(hunt.Flags), _busyDelay, cancellationToken).ConfigureAwait(false);
    }

    private GameText Asking(TreasureHunt hunt)
    {
        return hunt.Next switch
        {
            { Kind: HuntStepKind.Clue } clue => GameText.Of(HuntTexts.Text("AskClue"), NameOf(clue.Target), Arrow(clue.Direction), GameTextValue.Map(hunt.From)),
            { Kind: HuntStepKind.Phorreur } phorreur => GameText.Of(HuntTexts.Text("AskPhorreur"), Arrow(phorreur.Direction), GameTextValue.Map(hunt.From)),
            _ => GameText.Of(HuntTexts.Text("AskStep"), GameTextValue.Map(hunt.From)),
        };
    }

    private GameTextValue NameOf(int clueId)
    {
        return _tables.Clues.TryGetClue(clueId, out var clue) ? GameTextValue.Named(clue.NameId) : GameTextValue.Of(clueId.ToString(CultureInfo.InvariantCulture));
    }

    private void Unanswered(string message)
    {
        if (++_failures >= MostFailures)
            throw Failure(message, "FailNoAnswer");
    }

    private void Publish(GameText doing)
    {
        Volatile.Write(ref _report, new ActivityReport
        {
            Doing = doing,
            Counts =
            [
                new ActivityCount(GameText.Counted(HuntTexts.Text("CountDoneOne"), HuntTexts.Text("CountDoneMany"), _done)),
                new ActivityCount(GameText.Counted(HuntTexts.Text("CountFlagOne"), HuntTexts.Text("CountFlagMany"), _flags)),
                new ActivityCount(GameText.Counted(HuntTexts.Text("CountAskedOne"), HuntTexts.Text("CountAskedMany"), _asks)),
                new ActivityCount(GameText.Counted(HuntTexts.Text("CountLostOne"), HuntTexts.Text("CountLostMany"), _lost)),
            ],
        });
    }
}
