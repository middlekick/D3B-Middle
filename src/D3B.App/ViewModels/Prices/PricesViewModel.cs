using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.App.Controls.Tables;
using D3B.App.Hosting;
using D3B.App.Localization;
using D3B.App.ViewModels.Quests;
using D3B.App.ViewModels.Statistics;
using D3B.App.ViewModels.Studio;
using D3B.Bot.Auctions;
using D3B.Bot.Characters;
using D3B.Bot.Dungeons;
using D3B.Bot.Fighting;
using D3B.Bot.Prices;
using D3B.Data;
using D3B.Data.Items;
using D3B.Data.Monsters;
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
    private readonly AppPreferences? _preferences;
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
    private (IReadOnlyList<FarmEstimate>, int, CharacterKey?, CultureInfo, int, int)? _shown;
    private List<FarmZoneViewModel> _places = [];
    private PriceHistory? _history;
    private DungeonPasses? _passes;
    private ILookup<int, int>? _achievements;
    private TimeProvider _time = TimeProvider.System;
    private CultureInfo? _spoken;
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

    /// <summary>Gets what the estimates were corrected by, or why they are not (D781).</summary>
    [ObservableProperty]
    public partial string? CorrectionNote { get; private set; }

    /// <summary>Gets where to play first, and why (D782).</summary>
    [ObservableProperty]
    public partial string? Advice { get; private set; }

    /// <summary>Gets what can be wanted of a place.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<PriceChoiceViewModel> Priorities { get; private set; } = [];

    /// <summary>Gets what can be wanted besides.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<PriceChoiceViewModel> Others { get; private set; } = [];

    /// <summary>Gets or sets what is wanted first.</summary>
    [ObservableProperty]
    public partial PriceChoiceViewModel? First { get; set; }

    /// <summary>Gets or sets what is wanted as much, if anything: no more than two, or the ranking would say nothing (D782).</summary>
    [ObservableProperty]
    public partial PriceChoiceViewModel? Second { get; set; }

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

    /// <summary>Gets the items' columns (D819).</summary>
    public TableLayout Columns { get; }

    /// <summary>Gets the reckoning under way, for the tests to wait on.</summary>
    internal Task Reckoning { get; private set; } = Task.CompletedTask;

    /// <summary>Initializes a new instance of the <see cref="PricesViewModel"/> class.</summary>
    /// <param name="localizer">The localizer.</param>
    /// <param name="bots">The bots, whose characters the sub-areas are reckoned with.</param>
    /// <param name="profiles">The profiles, which a sub-area makes one of.</param>
    /// <param name="preferences">What the app remembers, or <see langword="null"/> to remember nothing.</param>
    public PricesViewModel(Localizer localizer, BotsViewModel bots, ProfilesViewModel profiles, AppPreferences? preferences = null)
    {
        Localizer = localizer;
        Share = new ShareViewModel(localizer);
        Sales = new SalesViewModel(localizer, preferences);
        Dungeons = new DungeonsViewModel(localizer);
        _bots = bots;
        _profiles = profiles;
        _preferences = preferences;
        Columns = new TableLayout(
            "Prices",
            preferences,
            new TableColumn("Icon", "", 36),
            new TableColumn("Name", "ColumnItem", 1.1) { Stretches = true },
            new TableColumn("Where", "ColumnWhere", 1.3) { Stretches = true },
            new TableColumn("Craft", "ColumnCraft", 1.1) { Stretches = true },
            new TableColumn("Price", "ColumnPrice", 140),
            new TableColumn("Change", "ColumnChange", 64),
            new TableColumn("History", "", 28) { HoldsMenu = true })
        { Sorted = ShowItems };
        KeptFilters.Attach(this, preferences, "Prices", nameof(OnlyMeasured), nameof(ShowsSeasonal), nameof(LeastLevel), nameof(MostLevel));
    }

    /// <summary>Shows what has a name, whatever the filters hid: what the search bar opens (D820).</summary>
    /// <param name="name">The name.</param>
    /// <param name="isPlace">Whether it is a place, or an item.</param>
    public void Seek(string name, bool isPlace)
    {
        (Source, Type, OnlyMeasured, ShowsSeasonal) = (Sources is [var every, ..] ? every : null, null, false, isPlace || ShowsSeasonal);
        (LeastLevel, MostLevel) = (1, HighestLevel);
        (ShowsOpen, ShowsDungeons) = (true, true);
        ShowCategory(PriceChoiceViewModel.Everything);
        Query = name;
        ShowTab(isPlace);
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
            _passes = services.GetService<DungeonPasses>();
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

        ReadPriorities();
        ReadCharacters();
        CanScan = Character is { IsActivityRunning: false };

        if (ShowsZones)
        {
            Reckon();
            ShowZones();
        }
    }

    /// <summary>Gets every place the page ranks, its filters apart: the map colors its zones by them (D807).</summary>
    /// <param name="services">The running host's services.</param>
    /// <returns>The places, the same list as long as no figure changes.</returns>
    public IReadOnlyList<FarmZoneViewModel> PlacesOf(IServiceProvider? services)
    {
        if (!ShowsZones || _prices is null)
            Refresh(services);

        Reckon();
        ShowZones();

        return _places;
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
            var source = Source?.Id ?? Kept(nameof(Source));
            var sort = Sort?.Id ?? Kept(nameof(Sort));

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

    private void ReadPriorities()
    {
        if (_spoken?.Equals(Localizer.Culture) is true)
            return;

        _spoken = Localizer.Culture;
        _filling = true;

        var (first, second) = (First?.Id ?? 0, Second?.Id ?? PriceChoiceViewModel.Everything);
        List<PriceChoiceViewModel> choices = [.. Enum.GetValues<ZonePriority>().Select(priority => new PriceChoiceViewModel((int)priority, Localizer[$"ZonePriority{priority}"]))];

        Priorities = choices;
        First = choices[first];
        Others = [new PriceChoiceViewModel(PriceChoiceViewModel.Everything, Localizer["ZonePriorityNone"]), .. choices];
        Second = Others.First(choice => choice.Id == second);
        _filling = false;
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

        sorted = Columns.Order(sorted, (item, column) => column switch
        {
            "Name" => item.Name,
            "Where" => item.Where.Length is 0 ? null : item.Where,
            "Craft" => item.Price - item.Cost,
            "Price" => item.Price,
            _ => item.Change,
        });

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

        var shown = (_estimates, _book?.Version ?? 0, Character?.Bot.Key, _culture, _prices.Version, Character?.Bot.State.FinishedAchievements.Count ?? 0);

        if (_shown is { } before && before.Equals(shown))
            return;

        _shown = shown;
        ProspectingNote = _reckoned is { Prospecting: > 0 } last ? Localizer.Format("PricesProspecting", last.Prospecting) : null;

        var played = Played(_prices);
        var expected = _estimates.ToLookup(estimate => (estimate.DungeonId, estimate.DungeonId is null ? estimate.SubAreaId : 0), estimate => estimate.PerHour);
        var correction = ZoneFigures.Correction(played.Where(place => place.Value.Figures.Trust > ZoneTrust.Fragile).Select(place => (place.Value.Figures.Gross, expected[place.Key].FirstOrDefault())));

        CorrectionNote = correction is { } share && Math.Abs(share - 1) >= 0.01 ? Localizer.Format("ZoneCorrected", Percent(share - 1)) : correction is null && _estimates.Count > 0 ? Localizer.Format("ZoneNotCorrected", ZoneFigures.LeastPlaces) : null;

        var seasonal = _estimates.Where(estimate => estimate.IsSeasonal).Select(estimate => estimate.SubAreaId).ToHashSet();
        var rows = played.ToDictionary(place => place.Key, place => Measured(place.Key.Dungeon, place.Value.SubArea, place.Value.Figures, place.Value.Times, expected[place.Key].FirstOrDefault(), correction ?? 1, seasonal.Contains(place.Value.SubArea)));

        foreach (var estimate in _estimates)
        {
            var fight = Localizer.Format(estimate.DungeonId is null ? "PricesFight" : "PricesRun", Math.Round(estimate.PerFight).ToString("N0", _culture), Span(estimate.Fight));
            var perHour = estimate.PerHour * (correction ?? 1);
            var row = Row(estimate.SubAreaId, estimate.DungeonId, perHour, fight, estimate.Best.Select(best => best.ItemId), estimate.IsSeasonal);

            row.Items = estimate.Items.ToDictionary(pair => pair.Key, pair => pair.Value / estimate.Fight.TotalHours);
            row.TrustTip = Localizer["ZoneTrustReckonedTip"];

            if (correction is not null)
                row.Figures = [.. row.Figures, Figure("ZoneReckonedAlone", Localizer.Format("PricesPerHour", Rounded(estimate.PerHour)))];

            rows.TryAdd((estimate.DungeonId, estimate.DungeonId is null ? estimate.SubAreaId : 0), row);
        }

        _places = [.. rows.Values];
        FilterZones();
    }

    private void FilterZones()
    {
        var query = Query.Trim();

        // The items the search names: a place is found by all it gives, not by its three best alone.
        var sought = query.Length is 0 ? [] : _known.Where(item => Holds(item.Name, query)).Select(item => item.Id).ToHashSet();
        var wanted = new[] { First?.Id, Second?.Id }.Where(id => id >= 0).Select(id => (ZonePriority)id!.Value).Distinct().DefaultIfEmpty(ZonePriority.Kamas).ToList();
        var kept = _places.Where(row => (ShowsSeasonal || !row.IsSeasonal || row.IsMeasured)
            && (row.IsDungeon ? ShowsDungeons : ShowsOpen)
            && (row.IsMeasured || !OnlyMeasured)
            && IsInLevels(row.Level)
            && (query.Length is 0 || Holds(row.Name, query) || row.Items.Keys.Any(sought.Contains))).ToList();
        var most = wanted.ToDictionary(priority => priority, priority => kept.Select(row => Ranked(row, priority, sought)).DefaultIfEmpty().Max());
        var ranked = kept.Select(row => (Row: row, Score: wanted.Sum(priority => most[priority] > 0 ? Math.Max(0, Ranked(row, priority, sought)) / most[priority] : 0) / wanted.Count))
            .OrderByDescending(pair => pair.Score).ThenByDescending(pair => pair.Row.Ranked).ToList();

        foreach (var (row, score) in ranked)
        {
            row.Share = 100 * score;
            row.Given = string.Join(" · ", wanted.Where(priority => priority is not ZonePriority.Kamas).DefaultIfEmpty(ZonePriority.Experience).Select(priority => Said(priority, Given(row, priority, sought))).Where(said => said.Length > 0));
        }

        Zones = [.. ranked.Select(pair => pair.Row)];
        Advice = wanted.Contains(ZonePriority.Resource) && sought.Count is 0 ? Localizer["ZoneWriteResource"]
            : ranked is not [{ Score: > 0 } best, ..] ? (_places.Count > 0 ? Localizer["ZoneNothingKnown"] : null)
            : Advised(best.Row, string.Join(", ", wanted.Select(priority => Said(priority, Given(best.Row, priority, sought))).Where(said => said.Length > 0)));
    }

    private static double? Given(FarmZoneViewModel row, ZonePriority priority, HashSet<int> sought)
    {
        return priority switch
        {
            ZonePriority.Experience => row.Experience,
            ZonePriority.Resource => row.Items.Where(pair => sought.Contains(pair.Key)).Sum(pair => pair.Value),
            ZonePriority.Job => row.Jobs,
            ZonePriority.Achievements => row.Achievements,
            ZonePriority.Archmonsters => row.Archmonsters,
            _ => row.PerHour,
        };
    }

    private static double Ranked(FarmZoneViewModel row, ZonePriority priority, HashSet<int> sought)
    {
        return priority is ZonePriority.Kamas ? row.Ranked : (Given(row, priority, sought) ?? 0) * (priority is ZonePriority.Achievements or ZonePriority.Archmonsters ? 1 : row.Weight);
    }

    private string Said(ZonePriority priority, double? given)
    {
        return given is not > 0 ? "" : priority is ZonePriority.Kamas ? Localizer.Format("PricesPerHour", Rounded(given.Value)) : Localizer.Format($"ZoneGives{priority}", given.Value.ToString(given < 10 ? "0.#" : "N0", _culture));
    }

    // Each advice says its reason, its hours and its trust: one that rests on little says so first (D782).
    private string Advised(FarmZoneViewModel row, string reasons)
    {
        return Localizer.Format("ZoneAdvice", row.Name, reasons, row.IsMeasured ? $"{row.Detail}, {row.TrustText}" : Localizer["ZoneNeverPlayed"])
            + (row.Trust is ZoneTrust.Fragile or ZoneTrust.Reckoned ? " " + Localizer["ZoneBeware"] : "");
    }

    private string Span(TimeSpan time)
    {
        return time.TotalSeconds < 100 ? Localizer.Format("PricesSeconds", Math.Round(time.TotalSeconds)) : Localizer.Format("PricesMinutes", time.TotalMinutes.ToString("0.#", _culture));
    }

    // What the sessions played there brought, the character's own when one is connected.
    private Dictionary<(int? Dungeon, int SubArea), (int SubArea, ZoneFigures Figures, IReadOnlyList<RunRecord> Times)> Played(PriceBook prices)
    {
        var own = Character?.Bot.Key;
        var places = new Dictionary<(int?, int), (int, ZoneFigures, IReadOnlyList<RunRecord>)>();
        var passes = (_passes?.All.Values ?? []).ToLookup(pass => pass.Character);

        foreach (var place in (_book?.Runs ?? []).Where(run => run.SubAreaId is not null && !run.IsLootUnknown && (own is not { } key || (run.AccountId == key.AccountId && run.CharacterId == key.CharacterId)))
            .Select(run => (Run: run, Dungeon: DungeonOf(run.SubAreaId!.Value))).GroupBy(pair => (pair.Dungeon, SubArea: pair.Dungeon is null ? pair.Run.SubAreaId!.Value : 0), pair => pair.Run))
        {
            var held = place.ToList();
            var figures = ZoneFigures.Of(held, prices, run => passes[new CharacterKey(run.AccountId, run.CharacterId)].Where(pass => pass.DungeonId == place.Key.Dungeon && pass.StartedAt >= run.StartedAt && pass.StartedAt <= run.StoppedAt).Sum(pass => prices.For(run.ServerId).WorthOf(pass.Spent)));

            if (figures.Played >= _leastPlayed && figures.IsFarmed)
                places[place.Key] = (held[0].SubAreaId!.Value, figures, held);
        }

        return places;
    }

    private FarmZoneViewModel Measured(int? dungeonId, int subAreaId, ZoneFigures figures, IReadOnlyList<RunRecord> runs, double expected, double correction, bool isSeasonal)
    {
        var sheets = runs.Select(run => _prices!.For(run.ServerId)).Distinct().ToList();
        var best = figures.Items.OrderByDescending(pair => pair.Value * sheets.Max(sheet => sheet.Prices.GetValueOrDefault(pair.Key))).Take(3).Select(pair => pair.Key);
        var detail = Localizer.Format("ZonePlayed", figures.Played.TotalHours.ToString("0.#", _culture), Localizer.Plural("StatisticsSessionCount", figures.Sessions), figures.Won.ToString("N0", _culture));
        var fights = figures.Won + figures.Lost;
        var row = Row(subAreaId, dungeonId, figures.Net, detail, best, isSeasonal);

        row.IsMeasured = true;
        row.Basis = Localizer["PricesMeasured"];
        row.Ranked = figures.Cautious(figures.Net, expected * correction);
        row.Weight = figures.Cautious(1, 0);
        row.Trust = figures.Trust;
        row.TrustText = Localizer[$"ZoneTrust{figures.Trust}"];
        row.TrustTip = Localizer[$"ZoneTrust{figures.Trust}Tip"];
        row.Split = Localizer.Format("PricesSplit", Rounded(figures.Received), Rounded(figures.Worth));
        row.Experience = figures.Experience;
        row.Jobs = figures.Jobs;
        row.Losses = fights > 0 ? figures.Lost / (double)fights : null;
        row.Travel = TravelOf(runs);
        row.Items = figures.Items;
        row.Figures =
        [
            .. new[]
            {
                Figure("ZoneCosts", figures.Costs > 0 ? Localizer.Format("PricesPerHour", figures.Costs.ToString("N0", _culture)) : ""),
                Figure("ZoneExperience", PerHour(figures.Experience)),
                Figure("ZoneJobs", PerHour(figures.Jobs)),
                Figure("ZoneItems", PerHour(figures.Items.Values.Sum())),
                Figure("ZoneWins", fights > 0 ? Localizer.Format("ZoneWinsOf", (figures.Won / (double)fights).ToString("P0", _culture), figures.Lost.ToString("N0", _culture)) : ""),
                Figure("ZoneFight", figures.Fight is { } lasts ? Span(lasts) : ""),
                Figure("ZoneTimes", PhaseText.Of(Localizer, runs) is { Length: > 0 } times ? times : Localizer["ZoneTimesUnknown"]),
                Figure("ZoneExpected", expected > 0 ? Localizer.Format("ZoneExpectedOf", Localizer.Format("PricesPerHour", Rounded(expected)), Localizer.Format("PricesPerHour", Rounded(figures.Gross)), Percent((figures.Gross / expected) - 1)) : ""),
            }.Where(figure => figure.Value.Length > 0),
            .. row.Figures,
        ];

        return row;
    }

    private ZoneFigure Figure(string name, string value)
    {
        return new ZoneFigure(Localizer[name], value);
    }

    private string PerHour(double count)
    {
        return count > 0 ? Localizer.Format("ZonePerHour", count.ToString(count < 10 ? "0.#" : "N0", _culture)) : "";
    }

    // The monsters met there: a dungeon's are those of all its rooms.
    private HashSet<int> MonstersOf(int subAreaId, int? dungeonId)
    {
        int[] held = dungeonId is { } id && _tables!.Dungeons.TryGetDungeon(id, out var dungeon) ? [.. _tables.Dungeons.SubAreasOf(dungeon)] : [subAreaId];

        return [.. held.SelectMany(part => _world!.Atlas.TryGetSubArea(part, out var subArea) ? _world.Atlas.MonstersOf(subArea).ToArray() : [])];
    }

    private static double? TravelOf(IReadOnlyList<RunRecord> runs)
    {
        var all = runs.Sum(run => run.Times.Values.Sum());

        return all > 0 ? runs.Sum(run => run.Times.GetValueOrDefault((int)RunPhase.Travel)) / (double)all : null;
    }

    /// <summary>Gets the achievements that ask for each monster.</summary>
    /// <param name="tables">The pack's tables.</param>
    /// <returns>Their ids, by monster.</returns>
    internal static ILookup<int, int> AchievementsByMonster(GameTables tables)
    {
        ArgumentNullException.ThrowIfNull(tables);

        return tables.Achievements.Achievements.ToArray()
            .SelectMany(achievement => tables.Achievements.ObjectivesOf(achievement).ToArray().Where(objective => objective.MonsterId > 0).Select(objective => (objective.MonsterId, achievement.Id)))
            .ToLookup(pair => pair.MonsterId, pair => pair.Id);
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

    private FarmZoneViewModel Row(int subAreaId, int? dungeonId, double perHour, string detail, IEnumerable<int> best, bool isSeasonal)
    {
        var name = _origins!.SubAreaName(subAreaId);
        var level = _world!.Atlas.TryGetSubArea(subAreaId, out var subArea) ? subArea.Level : 0;

        if (dungeonId is { } id && _tables!.Dungeons.TryGetDungeon(id, out var dungeon))
        {
            name = _origins.Name(dungeon.NameId, id);
            level = dungeon.OptimalLevel;
        }

        var monsters = MonstersOf(subAreaId, dungeonId);
        var finished = Character?.Bot.State.FinishedAchievements;
        int? achievements = finished is { Count: > 0 } done ? monsters.SelectMany(monster => (_achievements ??= AchievementsByMonster(_tables!))[monster]).Distinct().Count(id => !done.Contains(id)) : null;

        // A dungeon's rooms show no archmonster of the open world.
        var archmonsters = dungeonId is not null ? 0 : monsters.Count(monster => _tables!.Monsters.TryGetMonster(monster, out var kind) && (kind.Properties & MonsterProperties.IsMiniBoss) is not 0);

        return new FarmZoneViewModel(Make)
        {
            Id = subAreaId,
            DungeonId = dungeonId,
            Name = name,
            Level = level,
            LevelText = Localizer.Format("QuestsLevel", level),
            PerHour = perHour,
            Ranked = perHour,
            PerHourText = Localizer.Format("PricesPerHour", Rounded(perHour)),
            Basis = Localizer["PricesReckoned"],
            Detail = detail,
            Achievements = achievements,
            Archmonsters = archmonsters,
            Figures =
            [
                .. new[]
                {
                    Figure("ZoneAchievements", achievements is { } left ? left.ToString("N0", _culture) : ""),
                    Figure("ZoneArchmonsters", archmonsters > 0 ? archmonsters.ToString("N0", _culture) : ""),
                }.Where(figure => figure.Value.Length > 0),
            ],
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

    // A choice read from the client's data, kept by its number (D820).
    private int? Kept(string filter)
    {
        return int.TryParse(_preferences?.Filters.GetValueOrDefault($"Prices.{filter}"), CultureInfo.InvariantCulture, out var id) ? id : null;
    }

    private void Keep(string filter, PriceChoiceViewModel? choice, int first)
    {
        if (!_filling)
            _preferences?.RememberFilter($"Prices.{filter}", choice?.Id is { } id && id != first ? id.ToString(CultureInfo.InvariantCulture) : null);
    }

    partial void OnSourceChanged(PriceChoiceViewModel? value)
    {
        Keep(nameof(Source), value, PriceChoiceViewModel.Everything);
        ShowItems();
    }

    partial void OnSortChanged(PriceChoiceViewModel? value)
    {
        Keep(nameof(Sort), value, 0);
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

    partial void OnFirstChanged(PriceChoiceViewModel? value)
    {
        if (!_filling)
            FilterZones();
    }

    partial void OnSecondChanged(PriceChoiceViewModel? value)
    {
        if (!_filling)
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
