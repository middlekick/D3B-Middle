using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.App.Localization;
using D3B.App.ViewModels.Quests;
using D3B.App.ViewModels.Statistics;
using D3B.Bot.Auctions;
using D3B.Bot.Characters;
using D3B.Bot.Dungeons;
using D3B.Bot.Fighting;
using D3B.Bot.Prices;
using D3B.Data;
using D3B.Data.Items;
using D3B.Data.Texts;
using D3B.Data.World;
using D3B.Storage.Prices;
using D3B.Storage.Runs;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.App.ViewModels.Prices;

/// <summary>The prices' tab: what the items sell for and where they come from, and what an hour of fights brings by sub-area, measured or reckoned (D655).</summary>
internal sealed partial class PricesViewModel : ObservableObject
{
    // Longer lists are searched, not scrolled.
    private const int MostRows = 200;

    private const int HighestLevel = 200;

    // Measured on 3,386 crafted equipments: over that, the average price is a few exceptional rolls', not what a plain craft sells for.
    private const int MostGain = 10;

    private static readonly TimeSpan _leastPlayed = TimeSpan.FromMinutes(10);

    private readonly BotsViewModel _bots;
    private readonly ProfilesViewModel _profiles;
    private readonly List<Known> _known = [];

    private IServiceProvider? _services;
    private PriceBook? _prices;
    private RunBook? _book;
    private FarmEstimator? _estimator;
    private GameTables? _tables;
    private GameWorld? _world;
    private ItemOrigins? _origins;
    private GameIcons? _icons;
    private CultureInfo? _culture;
    private FrozenDictionary<int, long>? _read;
    private CharacterKey? _chosen;
    private (CharacterKey Character, FrozenDictionary<int, long> Prices, int? Level, int Prospecting)? _reckoned;
    private IReadOnlyList<FarmEstimate> _estimates = [];
    private (IReadOnlyList<FarmEstimate>, int, CharacterKey?, CultureInfo, int)? _shown;
    private List<FarmZoneViewModel> _places = [];
    private PriceHistory? _history;
    private TimeProvider _time = TimeProvider.System;
    private bool _filling;

    // The server the player chose to look at; else the last one entered.
    private int? _server;

    /// <summary>Gets the localizer.</summary>
    public Localizer Localizer { get; }

    /// <summary>Gets the items shown, the dearest first or those that rose the most.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<PriceItemViewModel> Items { get; private set; } = [];

    /// <summary>Gets the sub-areas shown, the most kamas an hour first.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<FarmZoneViewModel> Zones { get; private set; } = [];

    /// <summary>Gets the prospecting the estimates count, said; <see langword="null"/> before any (D700).</summary>
    [ObservableProperty]
    public partial string? ProspectingNote { get; private set; }

    /// <summary>Gets the characters connected, whose stats the sub-areas are reckoned with.</summary>
    public ObservableCollection<QuestCharacterViewModel> Characters { get; } = [];

    /// <summary>Gets the character reckoned with.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCharacter))]
    public partial BotViewModel? Character { get; private set; }

    /// <summary>Gets or sets what the names must hold.</summary>
    [ObservableProperty]
    public partial string Query { get; set; } = "";

    /// <summary>Gets the category shown, or -1 for them all.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEverything), nameof(IsEquipment), nameof(IsResource), nameof(IsConsumable))]
    public partial int Category { get; private set; } = PriceChoiceViewModel.Everything;

    /// <summary>Gets the types of the category shown.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<PriceChoiceViewModel> Types { get; private set; } = [];

    /// <summary>Gets or sets the type shown.</summary>
    [ObservableProperty]
    public partial PriceChoiceViewModel? Type { get; set; }

    /// <summary>Gets where the items may come from.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<PriceChoiceViewModel> Sources { get; private set; } = [];

    /// <summary>Gets or sets where the items shown come from.</summary>
    [ObservableProperty]
    public partial PriceChoiceViewModel? Source { get; set; }

    /// <summary>Gets what may come first.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<PriceChoiceViewModel> Sorts { get; private set; } = [];

    /// <summary>Gets or sets what comes first.</summary>
    [ObservableProperty]
    public partial PriceChoiceViewModel? Sort { get; set; }

    /// <summary>Gets or sets the least level shown.</summary>
    [ObservableProperty]
    public partial decimal? LeastLevel { get; set; } = 1;

    /// <summary>Gets or sets the most level shown.</summary>
    [ObservableProperty]
    public partial decimal? MostLevel { get; set; } = HighestLevel;

    /// <summary>Gets how many items the filters keep.</summary>
    [ObservableProperty]
    public partial string Count { get; private set; } = "";

    /// <summary>Gets whether the sub-areas of the open world show.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEveryPlace), nameof(IsOnlyOpen), nameof(IsOnlyDungeons))]
    public partial bool ShowsOpen { get; private set; } = true;

    /// <summary>Gets whether the dungeons show.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEveryPlace), nameof(IsOnlyOpen), nameof(IsOnlyDungeons))]
    public partial bool ShowsDungeons { get; private set; } = true;

    /// <summary>Gets or sets whether only the places already played show.</summary>
    [ObservableProperty]
    public partial bool OnlyMeasured { get; set; }

    /// <summary>Gets or sets whether the sub-areas open a few weeks a year show.</summary>
    [ObservableProperty]
    public partial bool ShowsSeasonal { get; set; }

    /// <summary>Gets the servers prices are known of (D758).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsServers))]
    public partial IReadOnlyList<StatisticsOptionViewModel> Servers { get; private set; } = [];

    /// <summary>Gets or sets the server whose prices and sales show.</summary>
    [ObservableProperty]
    public partial StatisticsOptionViewModel? Server { get; set; }

    /// <summary>Gets whether the owner's sales show.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsItems), nameof(ShowsServers), nameof(IsBrowsing))]
    public partial bool ShowsSales { get; private set; }

    /// <summary>Gets whether the dungeons show in place of the items (D774).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsItems), nameof(ShowsServers), nameof(IsBrowsing))]
    public partial bool ShowsDungeonTries { get; private set; }

    /// <summary>Gets whether the sub-areas show, rather than the items.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsItems), nameof(ShowsServers))]
    public partial bool ShowsZones { get; private set; }

    /// <summary>Gets whether the sub-areas are being reckoned.</summary>
    [ObservableProperty]
    public partial bool IsReckoning { get; private set; }

    /// <summary>Gets whether prices are known.</summary>
    [ObservableProperty]
    public partial bool HasPrices { get; private set; }

    /// <summary>Gets when the prices were read, and the day they are compared with.</summary>
    [ObservableProperty]
    public partial string Summary { get; private set; } = "";

    /// <summary>Gets whether the character shown can go and read the auction houses' prices: it is connected and plays nothing (D694).</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ScanCommand))]
    public partial bool CanScan { get; private set; }

    /// <summary>Gets whether every category shows.</summary>
    public bool IsEverything => Category is PriceChoiceViewModel.Everything;

    /// <summary>Gets whether the equipments show.</summary>
    public bool IsEquipment => Category is (int)ItemCategory.Equipment;

    /// <summary>Gets whether the resources show.</summary>
    public bool IsResource => Category is (int)ItemCategory.Resource;

    /// <summary>Gets whether the consumables show.</summary>
    public bool IsConsumable => Category is (int)ItemCategory.Consumable;

    /// <summary>Gets whether sub-areas and dungeons show.</summary>
    public bool IsEveryPlace => ShowsOpen && ShowsDungeons;

    /// <summary>Gets whether only the sub-areas show.</summary>
    public bool IsOnlyOpen => ShowsOpen && !ShowsDungeons;

    /// <summary>Gets whether only the dungeons show.</summary>
    public bool IsOnlyDungeons => ShowsDungeons && !ShowsOpen;

    /// <summary>Gets what gives the prices to others and takes theirs.</summary>
    public ShareViewModel Share { get; }

    /// <summary>Gets whether the items show.</summary>
    public bool ShowsItems => !ShowsZones && !ShowsSales && !ShowsDungeonTries;

    /// <summary>Gets whether the items or the sub-areas show, which are searched.</summary>
    public bool IsBrowsing => !ShowsSales && !ShowsDungeonTries;

    /// <summary>Gets whether a server may be chosen: the sub-areas are reckoned on their character's.</summary>
    public bool ShowsServers => !ShowsZones && Servers.Count > 1;

    /// <summary>Gets the owner's sales.</summary>
    public SalesViewModel Sales { get; }

    /// <summary>Gets the dungeons as they were tried (D774).</summary>
    public DungeonsViewModel Dungeons { get; }

    /// <summary>Gets whether a character is connected.</summary>
    public bool HasCharacter => Character is not null;

    /// <summary>Gets the reckoning under way, for the tests to wait on.</summary>
    internal Task Reckoning { get; private set; } = Task.CompletedTask;

    /// <summary>Initializes a new instance of the <see cref="PricesViewModel"/> class.</summary>
    /// <param name="localizer">The localizer.</param>
    /// <param name="bots">The bots, whose characters the sub-areas are reckoned with.</param>
    /// <param name="profiles">The profiles, which a sub-area makes one of.</param>
    public PricesViewModel(Localizer localizer, BotsViewModel bots, ProfilesViewModel profiles)
    {
        Localizer = localizer;
        Share = new ShareViewModel(localizer);
        Sales = new SalesViewModel(localizer);
        Dungeons = new DungeonsViewModel(localizer);
        _bots = bots;
        _profiles = profiles;
    }

    /// <summary>Reads what changed since: the prices, the sessions, the characters.</summary>
    /// <param name="services">The host's services, once it runs.</param>
    public void Refresh(IServiceProvider? services)
    {
        if (services is not null && _services is null)
        {
            _services = services;
            _prices = services.GetService<PriceBook>();
            _book = services.GetService<RunBook>();
            _history = services.GetService<PriceHistory>();
            _time = services.GetService<TimeProvider>() ?? TimeProvider.System;
            _tables = services.GetService<GameTables>();
            _world = services.GetService<GameWorld>();
            _icons = GameIcons.Of(_tables);

            if (_tables is not null && _world is not null && services.GetService<D3B.Data.Maps.GameMaps>() is not null)
                _estimator = services.GetService<FarmEstimator>();

            if (_tables is not null)
                _origins = new ItemOrigins(Localizer, _tables, services.GetService<GameTexts>(), _world, _estimator);
        }

        Share.Refresh(services);

        if (_prices is null)
            return;

        ReadServers(_prices);

        var server = _server ?? _prices.Server;

        Sales.Refresh(services, server);

        // Every dungeon's row is made again when a try goes on: only once looked at.
        if (ShowsDungeonTries)
            Dungeons.Refresh(services ?? _services, server);

        if (_tables is null)
            return;

        var sheet = _prices.For(server);

        if (!ReferenceEquals(_read, sheet.Prices) || !Localizer.Culture.Equals(_culture))
        {
            _read = sheet.Prices;
            _culture = Localizer.Culture;
            HasPrices = _read.Count > 0;
            Summary = sheet.Day is not { } day ? ""
                : sheet.DayBefore is { } before ? Localizer.Format("PricesSince", day.ToString("d", _culture), before.ToString("d", _culture))
                : Localizer.Format("PricesOf", day.ToString("d", _culture));

            if (sheet.Market.Count(read => sheet.MarketOf(read.Key) is not null) is > 0 and var read)
                Summary += " · " + Localizer.Plural("PricesReadCount", read);

            ReadItems(sheet, _tables, _origins!);
            ReadChoices(_tables, _origins!);
            ShowItems();
        }

        ReadCharacters();
        CanScan = Character is { IsActivityRunning: false };

        if (ShowsZones)
        {
            Reckon();
            ShowZones();
        }
    }

    private void ReadServers(PriceBook prices)
    {
        var servers = prices.Servers().Select(server => new StatisticsOptionViewModel(server.ToString(CultureInfo.InvariantCulture), server is 0 ? Localizer["PricesNoServer"] : Localizer.Format("StatisticsServer", server))).ToList();
        var shown = (_server ?? prices.Server).ToString(CultureInfo.InvariantCulture);

        _filling = true;

        // Set only when they change, or the chooser would lose what it shows.
        if (!servers.SequenceEqual(Servers))
            Servers = servers;

        if (Server?.Key != shown || !Servers.Contains(Server))
            Server = Servers.FirstOrDefault(server => server.Key == shown);

        _filling = false;
    }

    private PriceHistoryViewModel HistoryOf(int itemId, string name)
    {
        var server = _server ?? _prices!.Server;

        return new PriceHistoryViewModel(Localizer, name, _prices!.AveragesOf(itemId, server), () => _history?.OfAsync(server, itemId) ?? Task.FromResult<IReadOnlyList<(DateTime, ImmutableArray<long>)>>([]), _time.GetLocalNow().DateTime);
    }

    private void ReadItems(PriceSheet prices, GameTables tables, ItemOrigins origins)
    {
        _known.Clear();

        foreach (var (id, price) in prices.Prices)
        {
            if (!tables.Items.TryGetItem(id, out var item) || !tables.Items.TryGetType(item.TypeId, out var type))
                continue;

            var (source, where) = origins.Of(id);
            var cost = CraftCost.Of(tables.Recipes, id, prices.Prices);

            _known.Add(new Known(id, origins.Name(item.NameId, id), item.Level, type.CategoryId, type.Id, origins.Name(type.NameId, type.Id), price, prices.Averages.TryGetValue(id, out var average) && prices.Before.TryGetValue(id, out var before) && before > 0 ? ((double)average / before) - 1 : null, source, where, cost, prices.MarketOf(id), prices.Others.TryGetValue(id, out var shared) ? shared : null));
        }
    }

    // The same choices in the language spoken now, the one made kept.
    private void ReadChoices(GameTables tables, ItemOrigins origins)
    {
        _filling = true;

        try
        {
            var source = Source?.Id;
            var sort = Sort?.Id;

            Sources = [new PriceChoiceViewModel(PriceChoiceViewModel.Everything, Localizer["PricesEverySource"]), .. Enum.GetValues<ItemSource>().Where(value => value is not ItemSource.Other).Select(value => new PriceChoiceViewModel((int)value, Localizer[$"PricesSource{value}"]))];
            Source = Sources.FirstOrDefault(choice => choice.Id == source) ?? Sources[0];
            Sorts = [.. Enum.GetValues<PriceSort>().Select(value => new PriceChoiceViewModel((int)value, Localizer[$"PricesSort{value}"]))];
            Sort = Sorts.FirstOrDefault(choice => choice.Id == sort) ?? Sorts[0];
            ReadTypes(tables, origins);
        }
        finally
        {
            _filling = false;
        }
    }

    private void ReadTypes(GameTables tables, ItemOrigins origins)
    {
        var chosen = Type?.Id;
        var held = _known.Where(item => IsEverything || item.CategoryId == Category).Select(item => item.TypeId).ToHashSet();

        Types =
        [
            new PriceChoiceViewModel(PriceChoiceViewModel.Everything, Localizer["PricesEveryType"]),
            .. tables.Items.Types.ToArray().Where(type => held.Contains(type.Id)).Select(type => new PriceChoiceViewModel(type.Id, origins.Name(type.NameId, type.Id))).OrderBy(choice => choice.Name, StringComparer.Create(Localizer.Culture, true)),
        ];
        Type = Types.FirstOrDefault(choice => choice.Id == chosen) ?? Types[0];
    }

    private void ShowItems()
    {
        if (_filling)
            return;

        var query = Query.Trim();
        var culture = Localizer.Culture;
        var type = Type?.Id ?? PriceChoiceViewModel.Everything;
        var source = Source?.Id ?? PriceChoiceViewModel.Everything;
        var found = _known.Where(item => (IsEverything || item.CategoryId == Category)
                && (type is PriceChoiceViewModel.Everything || item.TypeId == type)
                && (source is PriceChoiceViewModel.Everything || (int)item.Source == source)
                && IsInLevels(item.Level)
                && (query.Length is 0 || Holds(item.Name, query) || Holds(item.Where, query)))
            .ToList();

        IEnumerable<Known> sorted = (PriceSort)(Sort?.Id ?? 0) switch
        {
            PriceSort.Rise => found.Where(item => item.Change is not null).OrderByDescending(item => item.Change),
            PriceSort.Gain => found.Where(item => item.Cost is { } cost && item.Price <= cost * MostGain).OrderByDescending(item => item.Price - item.Cost),
            _ => found.OrderByDescending(item => item.Price),
        };

        Items =
        [
            .. sorted
                .Take(MostRows)
                .Select(item => new PriceItemViewModel(new Lazy<PriceHistoryViewModel>(() => HistoryOf(item.Id, item.Name)))
                {
                    Icon = _icons?.Item(item.Id),
                    Name = item.Name,
                    Kind = Localizer.Format("PricesKind", item.TypeName, item.Level),
                    Where = item.Where,
                    Craft = item.Cost is { } cost ? Localizer.Format("PricesCraft", cost.ToString("N0", culture), (item.Price - cost).ToString("+#,0;-#,0;0", culture)) : "",
                    IsGain = item.Price > item.Cost,
                    Price = Localizer.Format("PricesKamas", item.Price.ToString("N0", culture)),
                    Change = item.Change is { } change ? Percent(change) : "",
                    IsUp = item.Change > 0.005,
                    IsDown = item.Change < -0.005,
                    IsRead = item.Market is not null,
                    Origin = Localizer[item.Market is not null ? "PricesRead" : item.Shared is null ? "PricesAverage" : "PricesShared"],
                    OriginTip = item.Market is { } market
                        ? Localizer.Format("PricesReadTip", market.ReadAt.ToLocalTime().ToString("g", culture), string.Join(Environment.NewLine, market.Lots.Zip(MarketPrice.Sizes).Where(lot => lot.First > 0).Select(lot => Localizer.Format("PricesLot", lot.Second.ToString("N0", culture), lot.First.ToString("N0", culture)))))
                        : item.Shared is { } shared ? Localizer.Plural("PricesSharedTip", shared.Sources) + " · " + shared.ReadAt.ToLocalTime().ToString("g", culture)
                        : Localizer["PricesAverageTip"],
                }),
        ];
        Count = found.Count > MostRows ? Localizer.Format("PricesFirst", MostRows, found.Count.ToString("N0", culture)) : Localizer.Plural("PricesCount", found.Count);
    }

    private bool IsInLevels(int level)
    {
        // An item, or a place, of no level is one of level 1.
        return Math.Max(1, level) >= (LeastLevel ?? 1) && level <= (MostLevel ?? HighestLevel);
    }

    private void ReadCharacters()
    {
        var online = _bots.Items.Where(bot => bot.IsConnected).ToList();
        var character = online.FirstOrDefault(bot => bot.Bot.Key == _chosen) ?? online.FirstOrDefault(bot => bot.IsChosen) ?? online.FirstOrDefault();

        if (character == Character && online.SequenceEqual(Characters.Select(row => row.Bot)))
            return;

        Character = character;
        Characters.Clear();

        foreach (var bot in online)
            Characters.Add(new QuestCharacterViewModel(bot, bot == character, ShowCharacter));
    }

    // Again only for another character, another level or new prices: a fight's spells move the characteristics all the time.
    private void Reckon()
    {
        if (_estimator is not { } estimator || Character?.Bot is not { } bot || IsReckoning || bot.State is not { Characteristics.IsEmpty: false, IsFighting: false } state || (_prices?.For(state.ServerId) ?? PriceSheet.Empty).Prices is not { Count: > 0 } prices)
            return;

        if (_reckoned is { } last && last.Character == bot.Key && ReferenceEquals(last.Prices, prices) && last.Level == state.Level && last.Prospecting == DropOdds.ProspectingOf(state))
            return;

        _reckoned = (bot.Key, prices, state.Level, DropOdds.ProspectingOf(state));
        Reckoning = ReckonAsync(estimator, state, prices);
    }

    private async Task ReckonAsync(FarmEstimator estimator, CharacterState state, FrozenDictionary<int, long> prices)
    {
        IsReckoning = true;

        try
        {
            _estimates = await Task.Run(() => estimator.Rank(state, prices, DateTimeOffset.UtcNow)).ConfigureAwait(true);
        }
        finally
        {
            IsReckoning = false;
        }

        ShowZones();
    }

    private void ShowZones()
    {
        if (_prices is null || _world is null || _culture is null)
            return;

        var shown = (_estimates, _book?.Version ?? 0, Character?.Bot.Key, _culture, _prices.Version);

        if (_shown is { } before && before.Equals(shown))
            return;

        _shown = shown;
        ProspectingNote = _reckoned is { Prospecting: > 0 } last ? Localizer.Format("PricesProspecting", last.Prospecting) : null;

        var rows = Measured(_prices).ToDictionary(row => (row.DungeonId, row.DungeonId is null ? row.Id : 0));

        foreach (var estimate in _estimates)
        {
            var fight = Localizer.Format(estimate.DungeonId is null ? "PricesFight" : "PricesRun", Math.Round(estimate.PerFight).ToString("N0", _culture), Span(estimate.Fight));

            rows.TryAdd((estimate.DungeonId, estimate.DungeonId is null ? estimate.SubAreaId : 0), Row(estimate.SubAreaId, estimate.DungeonId, estimate.PerHour, false, fight, estimate.Best.Select(best => best.ItemId), estimate.IsSeasonal));
        }

        _places = [.. rows.Values.OrderByDescending(row => row.PerHour)];
        FilterZones();
    }

    private void FilterZones()
    {
        var query = Query.Trim();
        List<FarmZoneViewModel> kept =
        [
            .. _places.Where(row => (ShowsSeasonal || !row.IsSeasonal || row.IsMeasured)
                && (row.IsDungeon ? ShowsDungeons : ShowsOpen)
                && (row.IsMeasured || !OnlyMeasured)
                && IsInLevels(row.Level)
                && (query.Length is 0 || Holds(row.Name, query) || row.Best.Any(best => Holds(best.Name, query)))),
        ];

        foreach (var row in kept)
            row.Share = kept[0].PerHour > 0 ? Math.Max(0, 100 * row.PerHour / kept[0].PerHour) : 0;

        Zones = kept;
    }

    private string Span(TimeSpan time)
    {
        return time.TotalSeconds < 100 ? Localizer.Format("PricesSeconds", Math.Round(time.TotalSeconds)) : Localizer.Format("PricesMinutes", time.TotalMinutes.ToString("0.#", _culture));
    }

    // What the sessions played there brought, the character's own when one is connected.
    private IEnumerable<FarmZoneViewModel> Measured(PriceBook prices)
    {
        var own = Character?.Bot.Key;
        var seasonal = _estimates.Where(estimate => estimate.IsSeasonal).Select(estimate => estimate.SubAreaId).ToHashSet();
        var runs = (_book?.Runs ?? []).Where(run => run.SubAreaId is not null && !run.IsLootUnknown && (own is not { } key || (run.AccountId == key.AccountId && run.CharacterId == key.CharacterId)));

        foreach (var place in runs.GroupBy(run => (Dungeon: DungeonOf(run.SubAreaId!.Value), SubArea: run.SubAreaId!.Value)).GroupBy(group => (group.Key.Dungeon, group.Key.Dungeon is null ? group.Key.SubArea : 0), group => group.AsEnumerable()))
        {
            var held = place.SelectMany(group => group).ToList();
            var subArea = held[0].SubAreaId!.Value;
            var played = TimeSpan.FromTicks(held.Sum(run => Math.Max(0, (run.StoppedAt - run.StartedAt).Ticks)));
            var fought = held.Sum(run => run.Kamas);
            var worth = held.Sum(run => prices.For(run.ServerId).WorthOf(run.Items));
            var kamas = fought + worth;

            if (played < _leastPlayed || kamas <= 0)
                continue;

            var best = held.SelectMany(run => run.Items.Select(pair => (pair.Key, Worth: pair.Value * prices.For(run.ServerId).Prices.GetValueOrDefault(pair.Key)))).GroupBy(pair => pair.Key).OrderByDescending(item => item.Sum(pair => pair.Worth)).Take(3).Select(item => item.Key);
            var detail = Localizer.Format("PricesPlayed", played.TotalHours.ToString("0.#", _culture), held.Sum(run => run.FightsWon).ToString("N0", _culture));

            yield return Row(subArea, place.Key.Dungeon, kamas / played.TotalHours, true, detail, best, seasonal.Contains(subArea), Localizer.Format("PricesSplit", Rounded(fought / played.TotalHours), Rounded(worth / played.TotalHours)));
        }
    }

    private int? DungeonOf(int subAreaId)
    {
        foreach (var dungeon in _tables!.Dungeons.Dungeons.Span)
        {
            if (_tables.Dungeons.SubAreasOf(dungeon).Contains(subAreaId))
                return dungeon.Id;
        }

        return null;
    }

    private FarmZoneViewModel Row(int subAreaId, int? dungeonId, double perHour, bool isMeasured, string detail, IEnumerable<int> best, bool isSeasonal, string split = "")
    {
        var name = _origins!.SubAreaName(subAreaId);
        var level = _world!.Atlas.TryGetSubArea(subAreaId, out var subArea) ? subArea.Level : 0;

        if (dungeonId is { } id && _tables!.Dungeons.TryGetDungeon(id, out var dungeon))
        {
            name = _origins.Name(dungeon.NameId, id);
            level = dungeon.OptimalLevel;
        }

        return new FarmZoneViewModel(Make)
        {
            Id = subAreaId,
            DungeonId = dungeonId,
            Name = name,
            Level = level,
            LevelText = Localizer.Format("QuestsLevel", level),
            PerHour = perHour,
            PerHourText = Localizer.Format("PricesPerHour", Rounded(perHour)),
            IsMeasured = isMeasured,
            Basis = Localizer[isMeasured ? "PricesMeasured" : "PricesReckoned"],
            Detail = detail,
            Split = split,
            Best = [.. best.Select(item => new FarmLootViewModel(_icons?.Item(item), _origins.ItemName(item)))],
            IsSeasonal = isSeasonal,
        };
    }

    private string Rounded(double perHour)
    {
        return (Math.Round(perHour / 1_000) * 1_000).ToString("N0", _culture);
    }

    private void Make(FarmZoneViewModel place)
    {
        if (_world is null || !_world.Atlas.TryGetSubArea(place.Id, out var subArea) || _profiles.Activities.FirstOrDefault(choice => choice.Definition?.Id == (place.IsDungeon ? DungeonsModule.ActivityId : FightingModule.ActivityId)) is not { Definition: { } definition } activity)
            return;

        var name = place.Name;

        for (var number = 2; _profiles.IsTaken(name, null); number++)
            name = $"{place.Name} {number}";

        object settings = place.DungeonId is { } dungeon
            ? new DungeonSettings { Dungeons = [dungeon] }
            : new FightSettings { Place = FightPlace.Chosen, Area = subArea.AreaId, SubAreas = [subArea.Id] };

        _profiles.Create(name, activity, definition.Settings.Write(settings));
    }

    private bool Holds(string text, string query)
    {
        return Localizer.Culture.CompareInfo.IndexOf(text, query, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;
    }

    private string Percent(double change)
    {
        return change.ToString("+0.#%;-0.#%;0%", Localizer.Culture);
    }

    private void ShowCharacter(BotViewModel bot)
    {
        _chosen = bot.Bot.Key;
        Characters.Clear();
        _estimates = [];
        Refresh(null);
    }

    partial void OnQueryChanged(string value)
    {
        ShowItems();
        FilterZones();
    }

    partial void OnServerChanged(StatisticsOptionViewModel? value)
    {
        if (_filling || value?.Key is not { } key)
            return;

        _server = int.Parse(key, CultureInfo.InvariantCulture);
        Refresh(null);
    }

    partial void OnTypeChanged(PriceChoiceViewModel? value)
    {
        ShowItems();
    }

    partial void OnSourceChanged(PriceChoiceViewModel? value)
    {
        ShowItems();
    }

    partial void OnSortChanged(PriceChoiceViewModel? value)
    {
        ShowItems();
    }

    partial void OnLeastLevelChanged(decimal? value)
    {
        ShowItems();
        FilterZones();
    }

    partial void OnMostLevelChanged(decimal? value)
    {
        ShowItems();
        FilterZones();
    }

    partial void OnOnlyMeasuredChanged(bool value)
    {
        FilterZones();
    }

    partial void OnShowsSeasonalChanged(bool value)
    {
        FilterZones();
    }

    [RelayCommand]
    private void ShowCategory(int category)
    {
        Category = category;

        if (_tables is null || _origins is null)
            return;

        _filling = true;
        ReadTypes(_tables, _origins);
        _filling = false;
        ShowItems();
    }

    [RelayCommand]
    private void ShowPlaces(string kind)
    {
        ShowsOpen = kind is not "Dungeons";
        ShowsDungeons = kind is not "Open";
        FilterZones();
    }

    // The character's own profile of it first, else the reading as it comes: the resources, the consumables and the runes.
    [RelayCommand(CanExecute = nameof(CanScan))]
    private void Scan()
    {
        if (Character is { IsActivityRunning: false } character && character.Activities.Where(choice => choice.Definition?.Id == AuctionsModule.ScanActivityId).OrderBy(choice => choice.Profile is null).FirstOrDefault() is { } reading)
            character.Start(reading);
    }

    [RelayCommand]
    private void ShowTab(bool zones)
    {
        (ShowsZones, ShowsSales, ShowsDungeonTries) = (zones, false, false);
        Refresh(null);
    }

    [RelayCommand]
    private void ShowSales()
    {
        (ShowsZones, ShowsSales, ShowsDungeonTries) = (false, true, false);
        Refresh(null);
    }

    [RelayCommand]
    private void ShowDungeonTries()
    {
        (ShowsZones, ShowsSales, ShowsDungeonTries) = (false, false, true);
        Refresh(null);
    }

    private sealed record Known(int Id, string Name, int Level, int CategoryId, int TypeId, string TypeName, long Price, double? Change, ItemSource Source, string Where, long? Cost, MarketPrice? Market, SharedPrice? Shared);
}
