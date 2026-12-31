using System.Collections.Immutable;
using D3B.Bot.Activities;
using D3B.Bot.Auctions;
using D3B.Bot.Banks;
using D3B.Bot.Characters;
using D3B.Bot.Crafting;
using D3B.Bot.Dungeons;
using D3B.Bot.Fighting;
using D3B.Bot.Fights;
using D3B.Bot.Journal;
using D3B.Bot.Localization;
using D3B.Bot.Runtime;
using D3B.Bot.Settings;
using D3B.Data;
using D3B.Data.Dungeons;
using D3B.Data.World;
using D3B.Network.Relay;
using D3B.Protocol.Game;

namespace D3B.Bot.Archmonsters;

/// <summary>Gathers the souls "L'éternelle moisson" asks for: the guardians through their dungeons, then the archmonsters, zone after zone (D710).</summary>
/// <remarks>
/// <para>
/// What is missing is counted from the quest's steps, the bags and the bank, which is read once when no run read it. Each
/// dungeon is run by the dungeons' own activity and each zone hunted by the hunts' own; this one chooses the next, has the
/// stones and keys they need, and says which groups are for it.
/// </para>
/// <para>
/// A soul stays out of reach for a reason, such as a key lacking, a stone too weak or a group too strong: it is said once, in
/// the journal and on the card, and the activity goes on to the next. It ends once nothing is left it may go for.
/// </para>
/// </remarks>
public sealed class OcreActivity : BotActivity
{
    private const int MostLostInARow = 3;
    private const int MostAsked = 3;
    private const int MostWarnings = 8;

    // Few maps take the same journey to reach as many: a zone's worth is not its density alone.
    private const int JourneyMaps = 10;

    // Measured on the captures: an archmonster stayed on its map 15 minutes and more.
    private static readonly TimeSpan _fresh = TimeSpan.FromMinutes(20);

    private readonly OcreSettings _settings;
    private readonly GameWorld _world;
    private readonly GameTables _tables;
    private readonly SoulHarvest _harvest;
    private readonly ArchmonsterSightings _sightings;
    private readonly CraftMeans? _means;
    private readonly AuctionBuyer _buyer;
    private readonly BankingPreferences _banking;
    private readonly BusyWait _busy = new();
    private readonly RecoveryLadder _bankings = new();
    private readonly HashSet<int> _loot = [];

    // What cannot be done, and why: by dungeon, zone and archmonster.
    private readonly Dictionary<int, GameText> _shutDungeons = [];
    private readonly Dictionary<int, GameText> _shutZones = [];
    private readonly Dictionary<int, GameText> _shutMonsters = [];
    private readonly HashSet<(int MonsterId, long MapId)> _left = [];
    private readonly List<GameText> _leftReasons = [];
    private readonly HashSet<int> _unfetched = [];
    private readonly HashSet<int> _unbought = [];
    private readonly Dictionary<int, int> _tries = [];
    private readonly Dictionary<int, int> _tours = [];
    private readonly Dictionary<int, int> _maps = [];
    private readonly Dictionary<int, long> _captured = [];
    private Dictionary<int, long>? _bagged;
    private HashSet<int> _sought = [];
    private List<SoulTarget> _missing = [];
    private DungeonActivity? _delve;
    private int _delved;
    private int _delvedMissing;
    private FightActivity? _hunt;
    private int _zone;
    private CraftActivity? _supply;
    private int _supplied;
    private RecentItems<JournalEntry>? _journal;
    private TimeProvider _time = TimeProvider.System;
    private DateTimeOffset? _since;
    private bool _bankRead;
    private int _asked;
    private int _lostInARow;
    private int _banks;
    private ActivityReport? _report;

    /// <inheritdoc/>
    public override string Name => "Ocre";

    /// <inheritdoc/>
    public override ActivityReport? Report => Volatile.Read(ref _report);

    /// <inheritdoc/>
    public override ActivityStatistics? Statistics => new() { Banks = Volatile.Read(ref _banks) };

    /// <inheritdoc/>
    public override bool RestartsAfterFailure => _settings.RestartAfterFailure;

    /// <inheritdoc/>
    public override bool UsesTeleports => _settings.UseZaaps;

    /// <inheritdoc/>
    public override bool BanksByTeleport => _banking.UseZaapsOf(false, _settings.UseZaaps);

    /// <inheritdoc/>
    public override bool FightsItsFights => true;

    /// <inheritdoc/>
    public override bool CapturesSouls => true;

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

    private BotActivity? Inner => (BotActivity?)_delve ?? (BotActivity?)_supply ?? _hunt;

    private bool SeeksArchmonsters => _settings.Souls is not OcreSouls.Guardians;

    private bool SeeksGuardians => _settings.Souls is not OcreSouls.Archmonsters && _settings.Monsters.Count is 0;

    /// <summary>Initializes a new instance of the <see cref="OcreActivity"/> class.</summary>
    /// <param name="settings">Which souls, and how they are gone for.</param>
    /// <param name="world">The installed build's world.</param>
    /// <param name="tables">The installed build's tables.</param>
    /// <param name="harvest">The souls the quest asks for.</param>
    /// <param name="sightings">Where the archmonsters were last seen.</param>
    /// <param name="means">What the host has to buy a stone or a key with; none is bought without it.</param>
    /// <param name="banking">The general banking settings (D405); the defaults when none is given.</param>
    public OcreActivity(OcreSettings settings, GameWorld world, GameTables tables, SoulHarvest harvest, ArchmonsterSightings sightings, CraftMeans? means = null, BankingPreferences? banking = null)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(tables);
        ArgumentNullException.ThrowIfNull(harvest);
        ArgumentNullException.ThrowIfNull(sightings);

        _settings = settings;
        _world = world;
        _tables = tables;
        _harvest = harvest;
        _sightings = sightings;
        _means = means;
        _banking = banking ?? new BankingPreferences();
        _buyer = new AuctionBuyer(settings, tables);
        _report = new ActivityReport { Doing = GameText.Of(OcreTexts.Text("DoingStart")) };
    }

    private static ActivityException Failure(string message, string key)
    {
        return new ActivityException(message, GameText.Of(FightTexts.Text(key)));
    }

    private static int LevelOf(CharacterState state)
    {
        return state.Level ?? 1;
    }

    /// <inheritdoc/>
    public override async Task<bool> StepAsync(BotContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);

        _journal = context.Actor.Journal;
        _time = context.Time;

        if (await _busy.WaitAsync(context, Failure, cancellationToken).ConfigureAwait(false) || context.State is not { MapId: not null })
            return true;

        // A dungeon entered is gone through to its door.
        if (_delve is { DungeonInside: not null })
        {
            await DelveAsync(context, cancellationToken).ConfigureAwait(false);

            return true;
        }

        if (await ReadQuestAsync(context, cancellationToken).ConfigureAwait(false) || await ReadBankAsync(context, cancellationToken).ConfigureAwait(false))
            return true;

        Count(context);

        if (_missing.Count is 0)
            return Over("DoingDone");

        _since ??= context.Time.GetUtcNow();

        if (_settings.Minutes > 0 && context.Time.GetUtcNow() - _since >= TimeSpan.FromMinutes(_settings.Minutes))
            return Over("DoingTimeOver");

        if (_delve is not null)
        {
            await DelveAsync(context, cancellationToken).ConfigureAwait(false);

            return true;
        }

        // What is being bought is bought whole, though one is already enough to go on.
        if (_supply is not null && await BuyAsync(context, _supplied, _settings.Stones, cancellationToken).ConfigureAwait(false))
            return true;

        return await NextDungeonAsync(context, cancellationToken).ConfigureAwait(false)
            || await TourAsync(context, cancellationToken).ConfigureAwait(false)
            || Over("DoingNothingLeft");
    }

    /// <inheritdoc/>
    public override InterruptionResponse OnInterrupted(Interruption reason)
    {
        _busy.Reset();

        return Inner?.OnInterrupted(reason) ?? InterruptionResponse.Resume;
    }

    /// <inheritdoc/>
    public override InterruptionResponse OnFightOver(FightEnd? ending, InterruptionResponse response)
    {
        if (ending is { } end)
            _loot.UnionWith(end.Items.Keys);

        var delving = _delve is not null;

        Inner?.OnFightOver(ending, response);

        if (ending is not { Outcome: FightOutcome.Lost })
        {
            _lostInARow = 0;

            return response;
        }

        if (++_lostInARow >= MostLostInARow)
            return InterruptionResponse.Stop;

        if (delving)
        {
            // A dungeon left after a loss is entered again from its door.
            Volatile.Write(ref _delve, null);

            if (_tables.Dungeons.TryGetDungeon(_delved, out var dungeon))
                Tried(dungeon, "NoteDungeonLost");
        }
        else if (_supply is null && _hunt is { } hunt)
        {
            foreach (var monster in hunt.Attacked.Where(_sought.Contains).Distinct())
                Shut(_shutMonsters, monster, GameText.Of(OcreTexts.Text("NoteBeaten"), NameOf(monster)));
        }

        return InterruptionResponse.Resume;
    }

    /// <inheritdoc/>
    public override Task RecoverAsync(BotContext context, Interruption reason, CancellationToken cancellationToken)
    {
        return Inner?.RecoverAsync(context, reason, cancellationToken) ?? base.RecoverAsync(context, reason, cancellationToken);
    }

    /// <inheritdoc/>
    /// <remarks>What was gained and what is out of reach stay; a zone or a dungeon a journey failed to is tried again.</remarks>
    public override void Restart()
    {
        _busy.Reset();
        _bankings.Reset();
        _shutZones.Clear();
        _hunt = null;
        _supply = null;
        Volatile.Write(ref _delve, null);
    }

    /// <inheritdoc/>
    public override bool IsFull(CharacterState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        return DungeonInside is null && _supply is null && state.MaxWeight > 0 && state.Weight * 100L >= (long)_banking.FullAt * state.MaxWeight;
    }

    /// <inheritdoc/>
    public override bool Deposits(InventoryItem stack)
    {
        ArgumentNullException.ThrowIfNull(stack);

        return _loot.Contains(stack.ItemId) && _tables.Items.IsDeposited(stack.ItemId) && !_tables.Items.IsEquipment(stack.ItemId) && !Keeps(stack);
    }

    /// <inheritdoc/>
    /// <remarks>The empty stones, the souls, which the quest is given from the bags, and the dungeons' keys.</remarks>
    public override bool Keeps(InventoryItem stack)
    {
        ArgumentNullException.ThrowIfNull(stack);

        return SoulCapture.Stones.ContainsKey(stack.ItemId) || _harvest.IsSoul(stack.ItemId) || !stack.Souls.IsDefaultOrEmpty || IsKey(stack.ItemId);
    }

    /// <inheritdoc/>
    public override async Task<bool> UnloadAsync(BotContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);

        Publish(GameText.Of(OcreTexts.Text("DoingBank")));

        if (await _bankings.TryAsync(context, "the bank", token => context.BankAsync(Deposits, 0, BanksByTeleport, token), banked => banked is BankOutcome.Done, cancellationToken).ConfigureAwait(false) is not BankOutcome.Done)
            return false;

        if (IsFull(context.State))
            throw new ActivityException("The character is still full once banked.", GameText.Of(OcreTexts.Text("FailStillFull"))) { IsFinal = true };

        _banks++;

        return true;
    }

    private bool IsKey(int itemId)
    {
        if (itemId is DungeonCatalog.KeyringItemId)
            return true;

        foreach (var required in _tables.Dungeons.Objects.Span)
        {
            if (required.ItemId == itemId)
                return true;
        }

        return false;
    }

    // The server names the quest without its step until the client asks for its details.
    private async Task<bool> ReadQuestAsync(BotContext context, CancellationToken cancellationToken)
    {
        if (_asked >= MostAsked || !context.State.Quests.TryGetValue(SoulHarvest.QuestId, out var progress) || progress.StepId is not null)
            return false;

        _asked++;

        var answered = context.Expect((side, message, _) => side is RelayDirection.FromServer && message is QuestDetailsEvent { Quest.QuestId: SoulHarvest.QuestId });

        await context.SendAsync(new QuestDetailsRequest { QuestId = SoulHarvest.QuestId }, cancellationToken).ConfigureAwait(false);
        await answered.WaitAsync(context.Delays.Answer, cancellationToken).ConfigureAwait(false);

        return true;
    }

    // A soul in the bank is not sought again: read once when no run read the account's.
    private async Task<bool> ReadBankAsync(BotContext context, CancellationToken cancellationToken)
    {
        if (_bankRead || !_settings.UseBank || _settings.Monsters.Count > 0 || context.Ledger.TryGet(context.State.Key.AccountId, context.State.ServerId, out _))
            return false;

        _bankRead = true;
        Publish(GameText.Of(OcreTexts.Text("DoingReadBank")));

        if (await _bankings.TryAsync(context, "the bank", token => context.BankAsync(Deposits, 0, BanksByTeleport, token), banked => banked is BankOutcome.Done, cancellationToken).ConfigureAwait(false) is BankOutcome.Done)
            _banks++;

        return true;
    }

    private void Count(BotContext context)
    {
        var state = context.State;
        var bags = _harvest.InBags(state);

        foreach (var (monster, count) in bags)
        {
            if (_bagged is not null && count > _bagged.GetValueOrDefault(monster))
                _captured[monster] = _captured.GetValueOrDefault(monster) + count - _bagged.GetValueOrDefault(monster);
        }

        _bagged = bags;

        var held = _harvest.Held(state, context.Ledger.TryGet(state.Key.AccountId, state.ServerId, out var bank) ? bank : null);

        _missing =
        [
            .. _settings.Monsters.Count > 0
                ? _settings.Monsters.Select(_harvest.Find).OfType<SoulTarget>().Where(target => !target.IsGuardian && _captured.GetValueOrDefault(target.MonsterId) < _settings.Copies)
                : _harvest.Targets.Where(target => (target.IsGuardian ? SeeksGuardians : SeeksArchmonsters) && _harvest.StandingOf(target, state, held) is SoulStanding.Missing),
        ];

        _sought = [.. _missing.Where(target => !target.IsGuardian).Select(target => target.MonsterId)];
    }

    // True while a dungeon is prepared or begun: the easiest first, as the quest's own steps do, those out of reach said and left.
    private async Task<bool> NextDungeonAsync(BotContext context, CancellationToken cancellationToken)
    {
        var dungeons = _tables.Dungeons;

        foreach (var group in _missing.Where(target => target is { IsGuardian: true, DungeonId: > 0 }).GroupBy(target => target.DungeonId)
            .Select(group => (Dungeon: dungeons.TryGetDungeon(group.Key, out var found) ? found : default, Souls: group.ToList()))
            .OrderBy(group => group.Dungeon.OptimalLevel).ThenBy(group => group.Dungeon.Id))
        {
            var dungeon = group.Dungeon;
            var name = GameTextValue.Named(dungeon.NameId);

            if (_shutDungeons.ContainsKey(dungeon.Id))
                continue;

            if (LevelOf(context.State) < dungeon.MinLevel)
            {
                Shut(_shutDungeons, dungeon.Id, GameText.Of(OcreTexts.Text("NoteDungeonLevel"), name, GameTextValue.Number(dungeon.MinLevel)));

                continue;
            }

            Publish(GameText.Of(OcreTexts.Text("DoingPrepare"), name));

            if (!DungeonActivity.CarriesKey(context.State, dungeons, dungeon))
            {
                foreach (var key in dungeons.ObjectsOf(dungeon).ToArray())
                {
                    if (DungeonActivity.Carried(context.State, key.ItemId) < key.Quantity && await HaveAsync(context, key.ItemId, key.Quantity, cancellationToken).ConfigureAwait(false))
                        return true;
                }

                if (!DungeonActivity.CarriesKey(context.State, dungeons, dungeon))
                {
                    Shut(_shutDungeons, dungeon.Id, GameText.Of(OcreTexts.Text("NoteDungeonKey"), name));

                    continue;
                }
            }

            // The room's level is not known before its door: the boss's highest is what a stone must capture for sure.
            var level = group.Souls.Max(soul => soul.MostLevel);

            if (await HaveStoneAsync(context, level, cancellationToken).ConfigureAwait(false))
                return true;

            if (SoulCapture.StoneFor(context.State.Inventory.Values, level) is null)
            {
                Shut(_shutDungeons, dungeon.Id, GameText.Of(OcreTexts.Text("NoteDungeonStone"), name, GameTextValue.Number(level)));

                continue;
            }

            _delved = dungeon.Id;
            _delvedMissing = group.Souls.Count;
            Volatile.Write(ref _delve, new DungeonActivity(
                new DungeonSettings
                {
                    Dungeons = [dungeon.Id],
                    Runs = 1,
                    LifeShare = _settings.Heal ? Math.Max(_settings.HealBelow, new DungeonSettings().LifeShare) : 1,
                    UseZaaps = _settings.UseZaaps,
                    GoOnFull = true,
                    CaptureSouls = true,
                    Challenges = _settings.Challenges,
                    ChosenChallenges = _settings.ChosenChallenges,
                    IgnoreSummons = _settings.IgnoreSummons,
                    Placement = _settings.Placement,
                    RestartAfterFailure = false,
                },
                _tables,
                _banking));

            return true;
        }

        return false;
    }

    private async Task DelveAsync(BotContext context, CancellationToken cancellationToken)
    {
        if (!_tables.Dungeons.TryGetDungeon(_delved, out var dungeon) || _delve is not { } delve)
            return;

        Publish(GameText.Of(OcreTexts.Text("DoingDungeon"), GameTextValue.Named(dungeon.NameId)));

        try
        {
            if (await delve.StepAsync(context, cancellationToken).ConfigureAwait(false))
                return;

            Volatile.Write(ref _delve, null);
            Count(context);

            // Gone through: a guardian whose soul did not come is tried again; one of several leaves the others their own tries.
            if (_missing.Count(target => target.DungeonId == dungeon.Id) < _delvedMissing)
                _tries.Remove(dungeon.Id);
            else
                Tried(dungeon, "NoteDungeonNoSoul");
        }
        catch (ActivityException exception)
        {
            Volatile.Write(ref _delve, null);
            Shut(_shutDungeons, dungeon.Id, exception.Reason ?? GameText.Of(OcreTexts.Text("NoteDungeonShut"), GameTextValue.Named(dungeon.NameId)));
        }
    }

    private void Tried(Dungeon dungeon, string key)
    {
        var tries = _tries[dungeon.Id] = _tries.GetValueOrDefault(dungeon.Id) + 1;

        if (tries >= _settings.DungeonTries)
            Shut(_shutDungeons, dungeon.Id, GameText.Of(OcreTexts.Text(key), GameTextValue.Named(dungeon.NameId), GameTextValue.Number(tries)));
    }

    // True while the archmonsters are hunted: the zones gone through least first, then one a missing archmonster was just seen in,
    // then the most missing for the fewest maps.
    private async Task<bool> TourAsync(BotContext context, CancellationToken cancellationToken)
    {
        var level = LevelOf(context.State);

        foreach (var target in _missing.Where(target => !target.IsGuardian && !_shutMonsters.ContainsKey(target.MonsterId)))
        {
            if (target.SubAreas.IsEmpty)
                Shut(_shutMonsters, target.MonsterId, GameText.Of(OcreTexts.Text("NoteNoZone"), NameOf(target.MonsterId)));
            else if (target.LeastLevel > level + _settings.LevelsAbove)
                Shut(_shutMonsters, target.MonsterId, GameText.Of(OcreTexts.Text("NoteTooHigh"), NameOf(target.MonsterId), GameTextValue.Number(target.LeastLevel)));
        }

        var hunted = _missing.Where(target => !target.IsGuardian && !_shutMonsters.ContainsKey(target.MonsterId)).ToList();
        var zones = hunted.SelectMany(target => target.SubAreas).Where(zone => !_shutZones.ContainsKey(zone)).CountBy(zone => zone).ToDictionary();

        _sought = [.. hunted.Select(target => target.MonsterId)];

        if (_hunt is not null && (!zones.ContainsKey(_zone) || _hunt.Tours > 0))
        {
            if (_hunt.Tours > 0)
                _tours[_zone] = _tours.GetValueOrDefault(_zone) + 1;

            _hunt = null;
        }

        if (zones.Count is 0)
            return false;

        // A stone for the highest of the zone's archmonsters at least; a group above it is left, and said.
        if (_hunt is null)
        {
            var now = context.Time.GetUtcNow();
            var fresh = hunted.Select(target => _sightings.LastOf(target.MonsterId)).OfType<ArchmonsterSighting>().Where(seen => now - seen.At < _fresh && !_left.Contains((seen.MonsterId, seen.MapId)))
                .Select(seen => _world.Atlas.TryGetPosition(seen.MapId, out var position) ? position.SubAreaId : 0).ToHashSet();

            _zone = zones.OrderBy(zone => _tours.GetValueOrDefault(zone.Key))
                .ThenBy(zone => fresh.Contains(zone.Key) ? 0 : 1)
                .ThenByDescending(zone => zone.Value / (double)(MapsOf(zone.Key) + JourneyMaps))
                .ThenBy(zone => zone.Key)
                .First().Key;
        }

        var highest = hunted.Where(target => target.SubAreas.Contains(_zone)).Max(target => target.MostLevel);
        var lowest = hunted.Where(target => target.SubAreas.Contains(_zone)).Min(target => target.LeastLevel);

        if (_hunt is null || SoulCapture.StoneFor(context.State.Inventory.Values, lowest) is null)
        {
            if (await HaveStoneAsync(context, highest, cancellationToken).ConfigureAwait(false))
                return true;

            if (SoulCapture.StoneFor(context.State.Inventory.Values, lowest) is null)
            {
                Shut(_shutZones, _zone, GameText.Of(OcreTexts.Text("NoteZoneStone"), GameTextValue.SubArea(_zone), GameTextValue.Number(lowest)));
                _hunt = null;

                return true;
            }
        }

        _hunt ??= HuntIn(_zone);
        Publish(GameText.Of(OcreTexts.Text("DoingTour"), GameTextValue.SubArea(_zone), GameTextValue.Number(zones[_zone])));

        try
        {
            await _hunt.StepAsync(context, cancellationToken).ConfigureAwait(false);
        }
        catch (ActivityException exception)
        {
            Shut(_shutZones, _zone, GameText.Of(OcreTexts.Text("NoteZoneShut"), GameTextValue.SubArea(_zone)));
            _hunt = null;

            if (exception.Reason is { } reason)
                Note(reason);
        }

        return true;
    }

    private int MapsOf(int subArea)
    {
        if (!_maps.TryGetValue(subArea, out var maps))
            _maps[subArea] = maps = HuntingGround.In(new FightSettings(), _world.Atlas, _world.Graph, [subArea]).Maps.Count;

        return maps;
    }

    private FightActivity HuntIn(int subArea)
    {
        return new FightActivity(
            new FightSettings
            {
                Mode = FightMode.Chosen,
                Monsters = [.. _harvest.Targets.Where(target => !target.IsGuardian).Select(target => target.MonsterId)],
                Place = FightPlace.Chosen,
                SubAreas = [subArea],
                IsolatedMaps = true,
                CaptureSouls = true,
                MostMonsters = _settings.MostMonsters,
                Heal = _settings.Heal,
                HealBelow = _settings.HealBelow,
                Food = _settings.Food,
                UseZaaps = _settings.UseZaaps,
                GoOnFull = true,
                Challenges = _settings.Challenges,
                ChosenChallenges = _settings.ChosenChallenges,
                IgnoreSummons = _settings.IgnoreSummons,
                Placement = _settings.Placement,
            },
            _world,
            _tables,
            banking: _banking)
        {
            Takes = Takes,
        };
    }

    // Which groups are for it: one holding an archmonster sought, none of its monsters too high, that a stone carried captures.
    private bool Takes(CharacterState state, MapMonsterGroup group)
    {
        var sought = group.Monsters.Select(member => member.MonsterId).FirstOrDefault(monster => _sought.Contains(monster) || (_settings.Duplicates && _harvest.Find(monster) is { IsGuardian: false } && !_shutMonsters.ContainsKey(monster)));

        if (sought is 0 || state.MapId is not { } mapId)
            return false;

        var top = group.Monsters.Max(member => member.Level);

        if (top > LevelOf(state) + _settings.LevelsAbove)
            return Leave(sought, mapId, "NoteGroupTooHigh", top);

        return SoulCapture.StoneFor(state.Inventory.Values, top) is not null || Leave(sought, mapId, "NoteGroupStone", top);
    }

    private bool Leave(int monster, long mapId, string key, int level)
    {
        if (_left.Add((monster, mapId)))
        {
            var reason = GameText.Of(OcreTexts.Text(key), NameOf(monster), GameTextValue.Map(mapId), GameTextValue.Number(level));

            _leftReasons.Add(reason);
            Note(reason);
        }

        return false;
    }

    // True while a stone that captures a level is had: the bank's smallest that does, else the cheapest to buy.
    private async Task<bool> HaveStoneAsync(BotContext context, int level, CancellationToken cancellationToken)
    {
        if (SoulCapture.StoneFor(context.State.Inventory.Values, level) is not null)
            return false;

        var stones = SoulCapture.Stones.Where(stone => stone.Value >= level).OrderBy(stone => stone.Value).Select(stone => stone.Key).ToList();

        foreach (var stone in stones)
        {
            if (await FetchAsync(context, stone, _settings.Stones, cancellationToken).ConfigureAwait(false))
                return true;
        }

        return await BuyAsync(context, stones.OrderBy(stone => _means?.Prices.For(context.State.ServerId).Averages.GetValueOrDefault(stone, long.MaxValue) ?? 0).First(), _settings.Stones, cancellationToken).ConfigureAwait(false);
    }

    private async Task<bool> HaveAsync(BotContext context, int itemId, int count, CancellationToken cancellationToken)
    {
        return await FetchAsync(context, itemId, count, cancellationToken).ConfigureAwait(false)
            || await BuyAsync(context, itemId, count, cancellationToken).ConfigureAwait(false);
    }

    // Takes from the bank what it holds of an item, up to a count: false when it gave none, which is not asked again.
    private async Task<bool> FetchAsync(BotContext context, int itemId, int count, CancellationToken cancellationToken)
    {
        if (!_settings.UseBank || _unfetched.Contains(itemId) || (context.Ledger.TryGet(context.State.Key.AccountId, context.State.ServerId, out var known) && known.Items.GetValueOrDefault(itemId) is 0))
            return false;

        var before = DungeonActivity.Carried(context.State, itemId);

        Publish(GameText.Of(OcreTexts.Text("DoingFetch"), GameTextValue.Item(itemId)));

        if (await _bankings.TryAsync(context, "the bank", token => context.GoToBankerAsync(BanksByTeleport, token), there => there is BankOutcome.Done, cancellationToken).ConfigureAwait(false) is BankOutcome.Done
            && await context.OpenBankAsync(cancellationToken).ConfigureAwait(false) is BankOutcome.Done)
        {
            foreach (var stack in context.State.Storage?.Stacks.Values.Where(stack => stack.ItemId == itemId).ToList() ?? [])
            {
                if (count - DungeonActivity.Carried(context.State, itemId) is > 0 and var lacking)
                    await context.TakeFromStorageAsync(stack.Uid, Math.Min(lacking, stack.Quantity), cancellationToken).ConfigureAwait(false);
            }

            await Task.Delay(context.Delays.Display, context.Time, cancellationToken).ConfigureAwait(false);
            await context.LeaveBankAsync(cancellationToken).ConfigureAwait(false);
        }

        if (DungeonActivity.Carried(context.State, itemId) > before)
            return true;

        _unfetched.Add(itemId);

        return false;
    }

    // Buys an item under the profile's most prices and budget, when it allows purchases: true while it goes on.
    private async Task<bool> BuyAsync(BotContext context, int itemId, int count, CancellationToken cancellationToken)
    {
        if (!_settings.AllowPurchases || _means is null || _unbought.Contains(itemId))
            return false;

        if (_supply is null || _supplied != itemId)
        {
            _supplied = itemId;
            _supply = new CraftActivity(
                new CraftSettings
                {
                    Items = [new ItemAmount(itemId, count)],
                    UseBank = false,
                    BankProducts = false,
                    CraftIngredients = false,
                    Harvest = false,
                    UseZaaps = _settings.UseZaaps,
                    AllowPurchases = true,
                    Budget = _settings.Budget,
                    MostShare = _settings.MostShare,
                    MostPrices = _settings.MostPrices,
                },
                _means,
                _buyer,
                obtains: true);
        }

        Publish(GameText.Of(OcreTexts.Text("DoingBuy"), GameTextValue.Item(itemId)));

        try
        {
            if (await _supply.StepAsync(context, cancellationToken).ConfigureAwait(false))
                return true;
        }
        catch (ActivityException exception)
        {
            if (exception.Reason is { } reason)
                Note(reason);
        }

        // Bought: another is, once these are spent. What kept it from being is said once.
        if (_supply.Left.Count > 0 || DungeonActivity.Carried(context.State, itemId) is 0)
        {
            _unbought.Add(itemId);

            foreach (var warning in _supply.Warnings)
                Note(warning);
        }

        _supply = null;

        return false;
    }

    private GameTextValue NameOf(int monsterId)
    {
        return GameTextValue.Named(_harvest.Find(monsterId)?.NameId ?? 0);
    }

    private void Shut(Dictionary<int, GameText> shut, int id, GameText reason)
    {
        shut[id] = reason;
        Note(reason);
    }

    private void Note(GameText text)
    {
        _journal?.Add(new ActivityNoteEntry(_time.GetUtcNow(), Name, text));
    }

    private bool Over(string key)
    {
        _hunt = null;
        _supply = null;
        Publish(GameText.Of(OcreTexts.Text(key)));

        return false;
    }

    private void Publish(GameText doing)
    {
        GameText[] reasons = [.. _shutDungeons.Values, .. _shutZones.Values, .. _leftReasons, .. _shutMonsters.Values];

        Volatile.Write(ref _report, new ActivityReport
        {
            Doing = doing,
            Counts =
            [
                new ActivityCount(GameText.Counted(OcreTexts.Text("CountMissingOne"), OcreTexts.Text("CountMissingMany"), _missing.Count)),
                new ActivityCount(GameText.Counted(OcreTexts.Text("CountCapturedOne"), OcreTexts.Text("CountCapturedMany"), (int)_captured.Values.Sum())),
                .. _buyer.Counts,
            ],
            Warnings = reasons.Length > MostWarnings
                ? [.. reasons.Take(MostWarnings), GameText.Of(OcreTexts.Text("MoreWarnings"), GameTextValue.Number(reasons.Length - MostWarnings))]
                : [.. reasons],
        });
    }
}
