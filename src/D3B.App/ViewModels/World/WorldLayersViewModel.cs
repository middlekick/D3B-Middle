using System.Globalization;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using D3B.App.Controls.WorldMaps;
using D3B.App.Controls;
using D3B.App.Localization;
using D3B.App.ViewModels.Prices;
using D3B.App.ViewModels.Settings;
using D3B.Bot.Archmonsters;
using D3B.Bot.Localization;
using D3B.Bot.Movement;
using D3B.Bot.Npcs;
using D3B.Bot.Quests;
using D3B.Bot.Runtime;
using D3B.Data;
using D3B.Data.Monsters;
using D3B.Data.Texts;
using D3B.Data.World;
using D3B.Data.WorldMaps;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.App.ViewModels.World;

/// <summary>The layers put over the map: where monsters, archmonsters, quests, achievements and NPCs are, and the passages shut (D806, D809).</summary>
/// <remarks>What is of a whole sub-area is one mark in its middle: a mark a map would cover the world.</remarks>
internal sealed partial class WorldLayersViewModel : ObservableObject
{
    /// <summary>The most layers the map shows at once, all kinds counted: more hides the map (D806).</summary>
    public const int Most = 5;

    // The points of interest have the ids of the client's, far under; the resources' are negative.
    private const int FirstId = 1_000_000;

    private const int MostNamed = 6;
    private const int Priority = 60;
    private const int AskedPriority = 110;

    // Each layer's own dot; what has an icon needs none.
    private static readonly Dictionary<WorldLayerKind, Color> _marks = new()
    {
        [WorldLayerKind.Monsters] = Color.Parse("#F08A3C"),
        [WorldLayerKind.Archmonsters] = Color.Parse("#F2C063"),
        [WorldLayerKind.Quests] = Color.Parse("#F7E25B"),
        [WorldLayerKind.Achievements] = Color.Parse("#B98AF5"),
        [WorldLayerKind.Npcs] = Color.Parse("#6EA8FE"),
        [WorldLayerKind.Closed] = StudioColors.Error,
    };

    private readonly Localizer _localizer;
    private readonly Func<BotActor?> _bot;
    private readonly Dictionary<int, List<(int X, int Y)>> _squares = [];
    private IReadOnlyList<(int SubArea, long? MapId, GameText Reason)> _closed = [];
    private IServiceProvider? _services;
    private GameTables? _tables;
    private GameTexts? _texts;
    private WorldAtlas? _atlas;
    private WorldMapIndex? _index;
    private ILookup<int, int>? _achievements;
    private QuestPlanner? _planner;
    private GameIcons? _icons;
    private object? _shown;
    private object? _sought;
    private int _world;
    private WorldLayerKind _kind;
    private bool _batching;

    /// <summary>Gets the layers, in the menu's order.</summary>
    public IReadOnlyList<WorldLayerViewModel> Layers { get; }

    /// <summary>Gets or sets what the names must hold: a monster, a quest, an NPC.</summary>
    [ObservableProperty]
    public partial string Query { get; set; } = "";

    /// <summary>Gets what the layers show on the world shown.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<WorldMapHint> Visible { get; private set; } = [];

    /// <summary>Gets whether the map shows as many layers as it can.</summary>
    [ObservableProperty]
    public partial bool IsFull { get; private set; }

    /// <summary>Gets whether the pack says where things are.</summary>
    [ObservableProperty]
    public partial bool IsAvailable { get; private set; }

    /// <summary>Gets or sets how many layers the map shows besides: points of interest, resources, zones' color.</summary>
    public Func<int> Others { get; set; } = () => 0;

    /// <summary>Gets or sets what is told when a layer is ticked or not.</summary>
    public Action? Changed { get; set; }

    /// <summary>Gets the search of the shut passages under way.</summary>
    public Task Seeking { get; private set; } = Task.CompletedTask;

    /// <summary>Initializes a new instance of the <see cref="WorldLayersViewModel"/> class.</summary>
    /// <param name="localizer">The texts.</param>
    /// <param name="bot">Gives the character the quests, the achievements and the passages are looked at for, if one is connected.</param>
    public WorldLayersViewModel(Localizer localizer, Func<BotActor?> bot)
    {
        _localizer = localizer;
        _bot = bot;
        Layers = [.. Enum.GetValues<WorldLayerKind>().Select(kind => new WorldLayerViewModel(kind, OnTicked) { Name = localizer[$"WorldLayer{kind}"] })];
    }

    /// <summary>Gets a world a monster lives in, the one shown first.</summary>
    /// <param name="monsterId">The monster.</param>
    /// <returns>The world, or <see langword="null"/> when none is known.</returns>
    public int? WorldOf(int monsterId)
    {
        if (_atlas is not { } atlas || _index is not { } index)
            return null;

        var zones = atlas.SubAreas.ToArray().Where(subArea => atlas.MonstersOf(subArea).Contains(monsterId)).Select(subArea => subArea.Id).ToHashSet();

        if (zones.Any(_squares.ContainsKey))
            return _world;

        foreach (var position in atlas.Positions.Span)
        {
            if (zones.Contains(position.SubAreaId) && index.TryPlace(position.MapId, out var world, out _, out _))
                return world;
        }

        return null;
    }

    /// <summary>Shows the monsters of a name, in place of the layers ticked when there is no room for one more.</summary>
    /// <param name="name">The name.</param>
    public void Seek(string name)
    {
        var monsters = Layers.First(layer => layer.Kind is WorldLayerKind.Monsters);

        if (!monsters.IsOn && IsFull)
            Tick([nameof(WorldLayerKind.Monsters)]);

        monsters.IsOn = true;
        Query = name;
    }

    private static List<(int SubArea, long? MapId, GameText Reason)> Closed(BotActor bot, IReadOnlyList<(int SubArea, HashSet<long> Maps)> places, DateTimeOffset now)
    {
        var rules = ShutWays.RulesOf(bot.State, now);
        var closed = new List<(int, long?, GameText)>();

        foreach (var (subArea, maps) in places)
        {
            if (ShutWays.Of(bot, maps, rules) is { } way)
                closed.Add((subArea, way.MapId, way.Reason));
        }

        return closed;
    }

    /// <summary>Uses the running host's pack, or none.</summary>
    /// <param name="services">The host's services.</param>
    /// <param name="atlas">The world.</param>
    /// <param name="index">Where its maps are.</param>
    public void Use(IServiceProvider? services, WorldAtlas atlas, WorldMapIndex index)
    {
        _services = services;
        _tables = services?.GetService<GameTables>();
        _texts = services?.GetService<GameTexts>();
        _atlas = atlas;
        _index = index;
        _icons = GameIcons.Of(_tables);
        _achievements = null;
        _planner = services?.GetService<QuestPlanner>();
        _shown = null;
        IsAvailable = _tables is not null;
        UseLayer(_world);
    }

    /// <summary>Shows what another world holds.</summary>
    /// <param name="world">The world's id.</param>
    public void UseLayer(int world)
    {
        _world = world;
        _squares.Clear();

        if (_atlas is { } atlas && _index is { } index)
        {
            foreach (var position in atlas.Positions.Span)
            {
                if (!index.TryPlace(position.MapId, out var layer, out var x, out var y) || layer != world)
                    continue;

                if (!_squares.TryGetValue(position.SubAreaId, out var squares))
                    _squares[position.SubAreaId] = squares = [];

                squares.Add((x, y));
            }
        }

        _shown = null;
        Refresh();
    }

    /// <summary>Gets the squares of a sub-area on the world shown.</summary>
    /// <param name="subArea">The sub-area.</param>
    /// <returns>Them, none when it is elsewhere.</returns>
    public IReadOnlyList<(int X, int Y)> SquaresOf(int subArea)
    {
        return _squares.GetValueOrDefault(subArea) ?? [];
    }

    /// <summary>Says the layers again once the language changed.</summary>
    public void Relabel()
    {
        foreach (var layer in Layers)
            layer.Name = _localizer[$"WorldLayer{layer.Kind}"];

        _shown = null;
        Refresh();
    }

    /// <summary>Ticks the layers kept from the last time.</summary>
    /// <param name="kinds">Their names.</param>
    public void Tick(IEnumerable<string> kinds)
    {
        var kept = kinds.ToHashSet(StringComparer.Ordinal);

        _batching = true;

        foreach (var layer in Layers)
            layer.IsOn = kept.Contains(layer.Kind.ToString()) && Layers.Count(other => other.IsOn && other != layer) + Others() < Most;

        _batching = false;
        Refresh();
    }

    /// <summary>Counts the layers again: one ticked elsewhere leaves room, or takes it.</summary>
    public void Recount()
    {
        IsFull = Layers.Count(layer => layer.IsOn) + Others() >= Most;

        foreach (var layer in Layers)
            layer.CanChange = layer.IsOn || !IsFull;
    }

    /// <summary>Reads again what changed: the character, what it did, what was met since.</summary>
    public void Refresh()
    {
        Recount();

        if (_atlas is null || _tables is not { } tables)
            return;

        var bot = _bot();
        var on = Layers.Where(layer => layer.IsOn).ToList();
        var shown = (
            string.Join(',', on.Select(layer => layer.Kind)), Query.Trim(), _world, _localizer.Culture, bot?.Key, bot?.State.Level,
            (bot?.State.FinishedQuests.Count, bot?.State.Quests.Count, bot?.State.FinishedAchievements.Count, _services?.GetService<KnownNpcs>()?.NpcCount, _closed, on.Exists(layer => layer.Kind is WorldLayerKind.Archmonsters) ? Seen(tables).Sum(seen => seen.At.Ticks / 1_000_000) : 0));

        if (on.Exists(layer => layer.Kind is WorldLayerKind.Closed))
            SeekClosed(bot);

        if (shown.Equals(_shown))
            return;

        _shown = shown;

        var marks = new List<WorldMapHint>();

        foreach (var layer in Layers)
        {
            var before = marks.Count;

            if (!layer.IsOn)
            {
                layer.Count = "";

                continue;
            }

            _kind = layer.Kind;

            switch (layer.Kind)
            {
                case WorldLayerKind.Monsters:
                    AddMonsters(marks, layer.Name, tables);

                    break;
                case WorldLayerKind.Archmonsters:
                    AddArchmonsters(marks, layer.Name, tables);

                    break;
                case WorldLayerKind.Quests:
                    AddQuests(marks, layer.Name, tables, bot);

                    break;
                case WorldLayerKind.Achievements:
                    AddAchievements(marks, layer.Name, tables, bot);

                    break;
                case WorldLayerKind.Npcs:
                    AddNpcs(marks, layer.Name, tables);

                    break;
                case WorldLayerKind.Closed:
                    AddClosed(marks, layer.Name);

                    break;
            }

            layer.Count = layer.Kind is WorldLayerKind.Achievements or WorldLayerKind.Closed && bot is null ? _localizer["WorldLayerNoCharacter"]
                : layer.Kind is WorldLayerKind.Closed && !Seeking.IsCompleted ? _localizer["WorldLayerSeeking"]
                : (marks.Count - before).ToString("N0", _localizer.Culture);
        }

        Visible = marks;
    }

    /// <summary>Says a mark pointed at, in the HUD.</summary>
    /// <param name="hit">What the pointer is on.</param>
    /// <returns>It, or <see langword="null"/> when it is no mark of a layer.</returns>
    public string? Describe(WorldMapHit hit)
    {
        return hit.Kind is WorldMapHitKind.Hint && int.TryParse(hit.Id, NumberStyles.None, CultureInfo.InvariantCulture, out var id) && id >= FirstId && id - FirstId < Visible.Count
            ? _localizer.Format("WorldHudHint", Visible[id - FirstId].Category, Visible[id - FirstId].Name, _localizer.Format("Coordinates", Visible[id - FirstId].X, Visible[id - FirstId].Y))
            : null;
    }

    partial void OnQueryChanged(string value)
    {
        Refresh();
    }

    private void OnTicked(WorldLayerViewModel layer)
    {
        if (_batching)
            return;

        Refresh();
        Changed?.Invoke();
    }

    private IEnumerable<ArchmonsterSighting> Seen(GameTables tables)
    {
        if (_services?.GetService<ArchmonsterSightings>() is not { } sightings)
            return [];

        return tables.Monsters.Monsters.ToArray().Where(monster => (monster.Properties & MonsterProperties.IsMiniBoss) is not 0).Select(monster => sightings.LastOf(monster.Id)).OfType<ArchmonsterSighting>();
    }

    private void AddMonsters(List<WorldMapHint> marks, string category, GameTables tables)
    {
        foreach (var subArea in _atlas!.SubAreas.Span)
        {
            var monsters = _atlas.MonstersOf(subArea).ToArray();

            if (monsters.Length is 0 || !_squares.ContainsKey(subArea.Id))
                continue;

            var kinds = monsters.Distinct().Select(id => (Id: id, Name: tables.Monsters.TryGetMonster(id, out var monster) ? Say(monster.NameId) : "#" + id.ToString(CultureInfo.InvariantCulture))).Where(monster => Holds(monster.Name)).OrderBy(monster => monster.Name, StringComparer.CurrentCultureIgnoreCase).ToList();

            if (kinds.Count > 0)
                Add(marks, category, Middle(_squares[subArea.Id]), $"{Say(subArea.NameId)} : {Named([.. kinds.Select(monster => monster.Name)])}", subArea.Level, () => _icons?.Monster(kinds[0].Id));
        }
    }

    private void AddArchmonsters(List<WorldMapHint> marks, string category, GameTables tables)
    {
        foreach (var seen in Seen(tables))
        {
            var name = tables.Monsters.TryGetMonster(seen.MonsterId, out var monster) ? Say(monster.NameId) : "";

            if (Holds(name) && PlaceOf(seen.MapId) is { } place)
                Add(marks, category, place, _localizer.Format("WorldLayerSeen", name, seen.At.ToLocalTime().ToString("g", _localizer.Culture)), 0, () => _icons?.Monster(seen.MonsterId));
        }
    }

    // Once the character is known, what it can begin; before, where every quest begins.
    private void AddQuests(List<WorldMapHint> marks, string category, GameTables tables, BotActor? bot)
    {
        var state = bot?.State;
        var gates = state is { FinishedQuests.Count: > 0 } or { Quests.Count: > 0 } && _planner is not null ? QuestGates.Of(tables.Quests, _planner, tables.Breeds, state, DateTimeOffset.UtcNow, QuestAutomation.Partial) : null;
        var found = new List<((int X, int Y) At, string Name)>();

        foreach (var quest in tables.Quests.Quests.Span)
        {
            if (state is not null && (state.Quests.ContainsKey(quest.Id) || (!quest.Repeats && state.FinishedQuests.Contains(quest.Id))))
                continue;

            if (gates is not null && gates.GateOf(quest).Access is not QuestAccess.Open)
                continue;

            var name = Say(quest.NameId);

            if (!Holds(name))
                continue;

            foreach (var place in tables.Quests.StartsOf(quest).ToArray().Select(start => PlaceOf(start.MapId)).OfType<(int X, int Y)>().Distinct())
                found.Add((place, _localizer.Format("WorldLayerLevel", name, quest.Level)));
        }

        foreach (var place in found.GroupBy(quest => quest.At, quest => quest.Name))
            Add(marks, category, place.Key, Named([.. place.Distinct()]), 0, null);
    }

    private void AddAchievements(List<WorldMapHint> marks, string category, GameTables tables, BotActor? bot)
    {
        // Nothing finished is what the server has not sent yet.
        if (bot?.State.FinishedAchievements is not { Count: > 0 } done)
            return;

        _achievements ??= PricesViewModel.AchievementsByMonster(tables);

        var names = tables.Achievements.Achievements.ToArray().ToDictionary(achievement => achievement.Id, achievement => achievement.NameId);

        foreach (var subArea in _atlas!.SubAreas.Span)
        {
            if (!_squares.TryGetValue(subArea.Id, out var squares))
                continue;

            var left = _atlas.MonstersOf(subArea).ToArray().SelectMany(monster => _achievements[monster]).Distinct().Where(id => !done.Contains(id)).Select(id => Say(names[id])).Where(Holds).ToList();

            if (left.Count > 0)
                Add(marks, category, Middle(squares), $"{Say(subArea.NameId)} : {Named(left)}", subArea.Level, null);
        }
    }

    private void AddNpcs(List<WorldMapHint> marks, string category, GameTables tables)
    {
        var names = new NpcNames(_localizer, tables, _texts);
        var npcs = (_services?.GetService<KnownNpcs>()?.Npcs.Select(npc => (npc.MapId, npc.NpcId)) ?? [])
            .Concat(tables.Quests.Starts.ToArray().Where(start => start.NpcId > 0).Select(start => (start.MapId, start.NpcId))).Distinct();

        foreach (var place in npcs.Select(npc => (At: PlaceOf(npc.MapId), Name: names.Npc(npc.NpcId))).Where(npc => npc.At is not null && Holds(npc.Name)).GroupBy(npc => npc.At!.Value, npc => npc.Name))
            Add(marks, category, place.Key, Named([.. place.Distinct().Order(StringComparer.CurrentCultureIgnoreCase)]), 0, null);
    }

    // One mark a passage and a reason, with how many sub-areas it shuts: none of two reasons on one map is hidden.
    private void AddClosed(List<WorldMapHint> marks, string category)
    {
        var says = new GameTextFormatter(_localizer, _services?.GetService<GameWorld>(), _texts, _tables);

        foreach (var passage in _closed.Where(way => way.MapId is not null).GroupBy(way => (MapId: way.MapId!.Value, Said: says.Say(way.Reason)), way => way.SubArea))
        {
            var behind = passage.Distinct().Select(id => _atlas!.TryGetSubArea(id, out var subArea) ? Say(subArea.NameId) : "").Where(name => name.Length > 0).ToList();

            if (PlaceOf(passage.Key.MapId) is { } place && (Holds(passage.Key.Said) || behind.Exists(Holds)))
                Add(marks, category, place, _localizer.Format("WorldLayerShuts", passage.Key.Said, Named(behind)), 0, null);
        }
    }

    // Every sub-area is asked of the whole world: done aside, again only for another character or one that went further.
    private void SeekClosed(BotActor? bot)
    {
        if (bot?.State is not { MapId: not null, Cell: not null } state || !Seeking.IsCompleted)
            return;

        var sought = (bot.Key, state.Level, state.FinishedQuests.Count, state.FinishedAchievements.Count, _closed.Any(way => way.MapId is null) ? state.SubAreaId : null);

        if (sought.Equals(_sought))
            return;

        _sought = sought;
        Seeking = SeekAsync(bot);
    }

    private async Task SeekAsync(BotActor bot)
    {
        var maps = _atlas!.Positions.ToArray().GroupBy(position => position.SubAreaId, position => position.MapId).ToDictionary(group => group.Key, group => group.ToHashSet());
        List<(int, HashSet<long>)> places = [.. _atlas.SubAreas.ToArray().Where(subArea => subArea.MonsterCount > 0 && maps.ContainsKey(subArea.Id)).Select(subArea => (subArea.Id, maps[subArea.Id]))];

        _closed = await Task.Run(() => Closed(bot, places, DateTimeOffset.UtcNow)).ConfigureAwait(true);
        _shown = null;
    }

    private void Add(List<WorldMapHint> marks, string category, (int X, int Y) at, string name, int level, Func<IImage?>? icon)
    {
        marks.Add(new WorldMapHint(FirstId + marks.Count, name, category, level, at.X, at.Y, Query.Trim().Length > 0 ? AskedPriority : Priority, icon, _marks.GetValueOrDefault(_kind)));
    }

    private (int X, int Y)? PlaceOf(long mapId)
    {
        return _index!.TryPlace(mapId, out var layer, out var x, out var y) && layer == _world ? (x, y) : null;
    }

    private static (int X, int Y) Middle(List<(int X, int Y)> squares)
    {
        var (x, y) = (squares.Average(square => square.X), squares.Average(square => square.Y));

        return squares.MinBy(square => ((square.X - x) * (square.X - x)) + ((square.Y - y) * (square.Y - y)));
    }

    private string Named(List<string> names)
    {
        return string.Join(", ", names.Take(MostNamed)) + (names.Count > MostNamed ? _localizer.Format("WorldLayerMore", names.Count - MostNamed) : "");
    }

    private bool Holds(string name)
    {
        var query = Query.Trim();

        return query.Length is 0 || _localizer.Culture.CompareInfo.IndexOf(name, query, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;
    }

    private string Say(int nameId)
    {
        return _texts is not null && _texts.TryGet(_localizer.GameLanguage, nameId, out var name) ? name : "#" + nameId.ToString(CultureInfo.InvariantCulture);
    }
}
