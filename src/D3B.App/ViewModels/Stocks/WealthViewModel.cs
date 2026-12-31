using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.App.Localization;
using D3B.App.ViewModels.Statistics;
using D3B.Bot.Characters;
using D3B.Bot.Prices;
using D3B.Bot.Stocks;
using D3B.Data;
using D3B.Data.Texts;
using D3B.Data.World;
using D3B.Storage.Accounts;
using D3B.Storage.Stocks;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.App.ViewModels.Stocks;

/// <summary>What the characters of a server own, where it is and what it is worth (D746 to D749).</summary>
/// <remarks>One server at a time: their kamas are never added. A place never opened is said unknown, never empty.</remarks>
internal sealed partial class WealthViewModel : ObservableObject
{
    // What is listed: the figures count everything, and the search finds the rest.
    private const int MostListed = 100;
    private const int DayCount = 30;

    // Items not owned are offered too, so that they can be protected before they come.
    private const int MostOffered = 20;
    private const int LeastTyped = 3;

    /// <summary>The house's tax on a price asked, paid when the lot is put on sale: every house of the captures says 2 %.</summary>
    private const double Tax = 0.02;

    private static readonly TimeSpan _old = TimeSpan.FromDays(7);

    private StockBook? _book;
    private WealthBook? _days;
    private PriceBook? _prices;
    private AccountBook? _accounts;
    private StockGuard? _guard;
    private StockRuleBook? _rules;
    private GameTables? _tables;
    private GameTextFormatter? _says;
    private GameIcons? _icons;
    private TimeProvider _time = TimeProvider.System;
    private (int Stocks, int Days, int? Prices, int? Accounts, int? Rules, DateOnly Day, CultureInfo Culture)? _read;
    private bool _rebuilding;

    /// <summary>Gets the app's texts.</summary>
    public Localizer Localizer { get; }

    /// <summary>Gets the servers something is known of.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<StatisticsOptionViewModel> Servers { get; private set; } = [];

    /// <summary>Gets or sets the server shown.</summary>
    [ObservableProperty]
    public partial StatisticsOptionViewModel? Server { get; set; }

    /// <summary>Gets or sets what the items' names are searched for.</summary>
    [ObservableProperty]
    public partial string Query { get; set; } = "";

    /// <summary>Gets the figures at the top: the whole, the kamas, the objects, the lots on sale.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<StatisticsTileViewModel> Tiles { get; private set; } = [];

    /// <summary>Gets what the figures leave out, said plainly; empty when nothing.</summary>
    [ObservableProperty]
    public partial string Notes { get; private set; } = "";

    /// <summary>Gets each place, what it holds and when it was last seen.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<LedgerRowViewModel> Places { get; private set; } = [];

    /// <summary>Gets the items owned, those worth the most first.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<WealthItemViewModel> Items { get; private set; } = [];

    /// <summary>Gets how many items there are, those listed among them.</summary>
    [ObservableProperty]
    public partial string ItemCount { get; private set; } = "";

    /// <summary>Gets the lots on sale, those that end first first.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<LedgerRowViewModel> Lots { get; private set; } = [];

    /// <summary>Gets how many lots there are, and what was paid to put them on sale.</summary>
    [ObservableProperty]
    public partial string LotCount { get; private set; } = "";

    /// <summary>Gets what each day changed, the latest first.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<LedgerRowViewModel> Days { get; private set; } = [];

    /// <summary>Gets the owner's rules on what may leave this server (D750).</summary>
    [ObservableProperty]
    public partial IReadOnlyList<StockRuleViewModel> Rules { get; private set; } = [];

    /// <summary>Gets whether the last change of the rules could not be written: it holds until D3B closes only.</summary>
    [ObservableProperty]
    public partial bool IsUnwritten { get; private set; }

    /// <summary>Gets or sets what names the profiles a reservation may be for.</summary>
    public Func<IEnumerable<string>>? ProfileNames { get; set; }

    /// <summary>Gets whether nothing is known yet.</summary>
    [ObservableProperty]
    public partial bool IsEmpty { get; private set; } = true;

    /// <summary>Initializes a new instance of the <see cref="WealthViewModel"/> class.</summary>
    /// <param name="localizer">The app's texts.</param>
    public WealthViewModel(Localizer localizer)
    {
        Localizer = localizer;
    }

    /// <summary>Reads what is owned again, once something changed.</summary>
    /// <param name="services">The host's services, once it runs.</param>
    public void Refresh(IServiceProvider? services)
    {
        if (services is not null && _book is null)
        {
            _book = services.GetService<StockBook>();
            _days = services.GetService<WealthBook>();
            _prices = services.GetService<PriceBook>();
            _accounts = services.GetService<AccountBook>();
            _guard = services.GetService<StockGuard>();
            _rules = services.GetService<StockRuleBook>();
            _tables = services.GetService<GameTables>();
            _time = services.GetService<TimeProvider>() ?? TimeProvider.System;
            _says = new GameTextFormatter(Localizer, services.GetService<GameWorld>(), services.GetService<GameTexts>(), services.GetService<GameTables>());
            _icons = GameIcons.Of(services.GetService<GameTables>());
        }

        if (_book is null || _days is null)
            return;

        var read = (_book.Version, _days.Version, _prices?.Version, _accounts?.Version, _guard?.Version, DateOnly.FromDateTime(_time.GetLocalNow().DateTime), Localizer.Culture);

        if (_read == read)
            return;

        _read = read;
        Rebuild();
    }

    partial void OnServerChanged(StatisticsOptionViewModel? value)
    {
        if (!_rebuilding)
            Rebuild();
    }

    partial void OnQueryChanged(string value)
    {
        if (!_rebuilding)
            Rebuild();
    }

    private void Rebuild()
    {
        if (_book is null || _days is null)
            return;

        var latest = _book.Stocks.Values.GroupBy(stock => stock.Key.ServerId).OrderByDescending(server => server.Max(stock => stock.At)).Select(server => server.Key).ToList();

        _rebuilding = true;

        // Set only when they change, or the chooser would lose what it shows.
        var servers = latest.Order().Select(server => new StatisticsOptionViewModel(server.ToString(CultureInfo.InvariantCulture), Localizer.Format("StatisticsServer", server))).ToList();

        if (!servers.SequenceEqual(Servers))
        {
            var chosen = Server?.Key ?? (latest.Count > 0 ? latest[0].ToString(CultureInfo.InvariantCulture) : null);

            Servers = servers;
            Server = servers.Find(server => server.Key == chosen);
        }

        _rebuilding = false;
        IsEmpty = Server is null;

        if (Server?.Key is not { } key)
            return;

        var serverId = int.Parse(key, CultureInfo.InvariantCulture);
        var prices = _prices?.For(serverId) ?? PriceSheet.Empty;
        var wealth = Wealth.Of(_book, serverId, prices);
        var stocks = _book.Stocks.Values.Where(stock => stock.Key.ServerId == serverId).ToList();
        var lots = _book.Lots.Values.Where(lot => lot.ServerId == serverId).OrderBy(lot => lot.EndsAt).ToList();
        var accounts = stocks.Select(stock => stock.Key.AccountId).Distinct().ToList();
        var never = accounts.SelectMany(account => new[] { StockPlace.Bank, StockPlace.HavenBag }.Select(place => new StockKey(place, account, serverId))).Where(place => !_book.Stocks.ContainsKey(place)).ToList();
        var old = stocks.Count(IsOld);

        Tiles =
        [
            new StatisticsTileViewModel(Localizer["WealthTotal"], Number(wealth.Total), Localizer["WealthTotalDetail"]),
            new StatisticsTileViewModel(Localizer["WealthKamas"], Number(wealth.Kamas), Localizer["WealthKamasDetail"]),
            new StatisticsTileViewModel(Localizer["WealthStocks"], Number(wealth.Stocks), wealth.Unpriced > 0 ? Localizer.Plural("StatisticsUnpriced", wealth.Unpriced) : Localizer["WealthStocksDetail"]),
            new StatisticsTileViewModel(Localizer["WealthLots"], Number(wealth.Lots), Localizer.Format("WealthLotsDetail", Number(wealth.Asked))),
        ];
        Notes = string.Join(" · ", new[]
        {
            never.Count > 0 ? Localizer.Plural("WealthNever", never.Count) : "",
            old > 0 ? Localizer.Plural("WealthOld", old) : "",
        }.Where(note => note.Length > 0));
        Places =
        [
            .. stocks.OrderBy(stock => stock.Key.AccountId).ThenBy(stock => stock.Key.Place).ThenBy(stock => NameOf(stock.Key, accounts), StringComparer.Create(Localizer.Culture, true)).Select(stock => PlaceOf(stock, accounts, prices)),
            .. never.Select(place => new LedgerRowViewModel(NameOf(place, accounts), Localizer["WealthNeverOpened"], Localizer["WealthUnknown"])),
        ];
        RebuildItems(wealth, stocks, lots, accounts, prices, serverId);
        RebuildRules(serverId);
        LotCount = lots.Count is 0 ? "" : $"{Localizer.Plural("WealthLotCount", lots.Count)} · {Localizer.Format("WealthTax", Number((long)(wealth.Asked * Tax)))}";
        Lots = [.. lots.Take(MostListed).Select(LotOf)];
        Days = [.. _days.Days.Where(day => day.ServerId == serverId).Reverse().Take(DayCount).Select(DayOf)];
    }

    private void RebuildItems(Wealth wealth, List<KnownStock> stocks, List<KnownLot> lots, List<long> accounts, PriceSheet prices, int serverId)
    {
        var compare = Localizer.Culture.CompareInfo;
        var query = Query.Trim();
        var found = wealth.Items
            .Select(item => (Id: item.Key, Count: item.Value, Name: NameOfItem(item.Key), Worth: item.Value * prices.Prices.GetValueOrDefault(item.Key)))
            .Where(item => Holds(item.Name))
            .OrderByDescending(item => item.Worth).ThenByDescending(item => item.Count).ThenBy(item => item.Id)
            .ToList();
        var onSale = lots.ToLookup(lot => lot.ItemId);
        var characters = stocks.Where(stock => stock.Key.CharacterId is not 0).Select(stock => new CharacterKey(stock.Key.AccountId, stock.Key.CharacterId)).Distinct()
            .Select(character => new StatisticsOptionViewModel(character.CharacterId.ToString(CultureInfo.InvariantCulture), CharacterName(character))).ToList();
        var profiles = ProfileNames?.Invoke().ToList() ?? [];

        if (query.Length >= LeastTyped && _tables is { } tables)
            found.AddRange(tables.Items.Items.ToArray().Where(item => !wealth.Items.ContainsKey(item.Id)).Select(item => (item.Id, 0L, Name: NameOfItem(item.Id), 0L)).Where(item => Holds(item.Name)).OrderBy(item => item.Name.Length).ThenBy(item => item.Id).Take(MostOffered));

        ItemCount = found.Count > MostListed ? Localizer.Format("StatisticsRunsListed", MostListed, Number(found.Count)) : Number(found.Count);
        Items =
        [
            .. found.Take(MostListed).Select(item => new WealthItemViewModel(
                _icons?.Item(item.Id),
                item.Name,
                string.Join(" · ", stocks.Where(stock => stock.Key.Place is not StockPlace.GuildChest && stock.Items.ContainsKey(item.Id))
                    .Select(stock => $"{NameOf(stock.Key, accounts)} {Number(stock.Items[item.Id])}{(Local(stock.At).Date == _time.GetLocalNow().Date ? "" : $" ({Local(stock.At).ToString("d", Localizer.Culture)})")}")
                    .Concat(onSale[item.Id].Any() ? [$"{Localizer["WealthLots"]} {Number(onSale[item.Id].Sum(lot => (long)lot.Quantity))}"] : [])),
                Number(item.Count),
                prices.Prices.TryGetValue(item.Id, out var price) ? Localizer.Format("WealthWorth", Number(item.Worth), Number(price)) : Localizer["WealthNoPrice"],
                HeldBack(item.Id, stocks, serverId),
                _rules is null ? null : new Lazy<StockRuleEditorViewModel>(() => new StockRuleEditorViewModel(Localizer, item.Id, TypeOf(item.Id), serverId, characters, profiles, AddAsync)))),
        ];

        bool Holds(string name)
        {
            return query.Length is 0 || compare.IndexOf(name, query, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;
        }
    }

    // What the rules hold back of an item, and what is left to sell or give; empty when no rule names it.
    private string HeldBack(int itemId, List<KnownStock> stocks, int serverId)
    {
        var type = TypeOf(itemId).Id;
        var rules = RulesOf(serverId).Where(rule => rule.ItemId == itemId || (rule.TypeId is not 0 && rule.TypeId == type)).ToList();

        if (rules.Count is 0)
            return "";

        if (rules.Exists(rule => rule.Kind is StockRuleKind.Protect))
            return Localizer[rules.Exists(rule => rule.Kind is StockRuleKind.Protect && rule.CharacterId is 0) ? "RuleProtected" : "RuleProtectedForOne"];

        var reserved = rules.Where(rule => rule.Kind is StockRuleKind.Reserve).Sum(rule => rule.Quantity);
        var kept = rules.Where(rule => rule.Kind is StockRuleKind.Keep).Select(rule => rule.Quantity).DefaultIfEmpty().Max();
        var held = stocks.Where(stock => stock.Key.Place is StockPlace.Bags or StockPlace.Bank or StockPlace.HavenBag && !IsOld(stock)).Sum(stock => stock.Items.GetValueOrDefault(itemId));

        return string.Join(" · ", new[]
        {
            reserved > 0 ? Localizer.Format("RuleReserved", Number(reserved)) : "",
            kept > 0 ? Localizer.Format("RuleKept", Number(kept)) : "",
            Localizer.Format("RuleFree", Number(Math.Max(0, held - reserved - kept))),
        }.Where(part => part.Length > 0));
    }

    private IEnumerable<StockRule> RulesOf(int serverId)
    {
        return (_guard?.Rules ?? []).Where(rule => rule.ServerId is 0 || rule.ServerId == serverId);
    }

    private void RebuildRules(int serverId)
    {
        var rules = RulesOf(serverId).ToList();

        Rules =
        [
            .. rules.Select((rule, index) => new StockRuleViewModel(
                rule.TypeId is 0 ? NameOfItem(rule.ItemId) : Localizer.Format("RuleType", _says?.ItemType(rule.TypeId) ?? $"{rule.TypeId}"),
                string.Join(" · ", new[]
                {
                    rule.Kind switch
                    {
                        StockRuleKind.Protect => Localizer["RuleProtected"],
                        StockRuleKind.Keep => Localizer.Format("RuleKept", Number(rule.Quantity)),
                        _ => $"{Localizer.Format("RuleReserved", Number(rule.Quantity))} ({(rule.Profile is { } profile ? Localizer.Format("RuleUseProfile", profile) : Localizer[$"RuleUse{rule.Use}"])})",
                    },
                    rule.CharacterId is not 0 ? CharacterName(_book!.Stocks.Keys.Where(key => key.CharacterId == rule.CharacterId).Select(key => new CharacterKey(key.AccountId, key.CharacterId)).FirstOrDefault(new CharacterKey(0, rule.CharacterId))) : rule.ServerId is 0 ? Localizer["RuleEverywhere"] : "",
                    Local(rule.CreatedAt).ToString("d", Localizer.Culture),
                }.Where(part => part.Length > 0)),
                rule.Kind is StockRuleKind.Reserve && rules.Take(index).Any(other => other.Kind is StockRuleKind.Reserve && other.ItemId == rule.ItemId),
                new AsyncRelayCommand(() => ChangeAsync(book => book.RaiseAsync(rule.Id))),
                new AsyncRelayCommand(() => ChangeAsync(book => book.RemoveAsync(rule.Id))))),
        ];
    }

    private Task AddAsync(StockRule rule)
    {
        return ChangeAsync(book => book.AddAsync(rule with { CreatedAt = _time.GetUtcNow() }));
    }

    private async Task ChangeAsync(Func<StockRuleBook, Task<bool>> change)
    {
        if (_rules is null)
            return;

        IsUnwritten = !await change(_rules);
        Rebuild();
    }

    private string NameOfItem(int itemId)
    {
        return _says?.Item(itemId) ?? itemId.ToString(Localizer.Culture);
    }

    private (int Id, string Name) TypeOf(int itemId)
    {
        return _tables is { } tables && tables.Items.TryGetItem(itemId, out var item) ? (item.TypeId, _says?.ItemType(item.TypeId) ?? $"{item.TypeId}") : (0, "");
    }

    private string CharacterName(CharacterKey character)
    {
        return _accounts?.Find(character)?.Name ?? character.CharacterId.ToString(CultureInfo.InvariantCulture);
    }

    private LedgerRowViewModel PlaceOf(KnownStock stock, List<long> accounts, PriceSheet prices)
    {
        var details = new[]
        {
            Localizer.Format("WealthSeen", Local(stock.At).ToString("g", Localizer.Culture)),
            stock.Kamas is { } kamas ? Localizer.Format("WealthHolds", Number(kamas)) : "",
            stock.Key.Place is StockPlace.GuildChest ? Localizer["WealthNotCounted"] : "",
            IsOld(stock) ? Localizer["WealthReopen"] : "",
        };

        return new LedgerRowViewModel(NameOf(stock.Key, accounts), string.Join(" · ", details.Where(detail => detail.Length > 0)), Number(prices.WorthOf(stock.Items) + (stock.Kamas ?? 0)));
    }

    private LedgerRowViewModel LotOf(KnownLot lot)
    {
        var now = _time.GetUtcNow();
        var left = Math.Max(0, (int)Math.Ceiling((lot.EndsAt - now).TotalDays));

        return new LedgerRowViewModel(
            $"{Number(lot.Quantity)} × {_says?.Item(lot.ItemId) ?? lot.ItemId.ToString(Localizer.Culture)}",
            $"{Localizer.Format("WealthPut", Local(lot.PutAt).ToString("d", Localizer.Culture))} · {(left is 0 ? Localizer["WealthEnded"] : Localizer.Plural("WealthLeft", left))}",
            Number(lot.Price));
    }

    private LedgerRowViewModel DayOf(KeptWealth day)
    {
        var details = new[]
        {
            Number(day.Total),
            day.PriceEffect is not 0 ? Localizer.Format("WealthPriceEffect", Signed(day.PriceEffect)) : "",
            day.Found is not 0 ? Localizer.Format("WealthFound", Signed(day.Found)) : "",
        };

        return new LedgerRowViewModel(day.Day.ToString("D", Localizer.Culture), string.Join(" · ", details.Where(detail => detail.Length > 0)), day.Gained is { } gained ? Signed(gained) : Localizer["WealthFirstDay"], day.Gained > 0, day.Gained < 0);
    }

    // A place shared by an account's characters is named by the account only when there are several.
    private string NameOf(StockKey key, List<long> accounts)
    {
        var place = Localizer[$"WealthPlace{key.Place}"];
        var owner = key.CharacterId is not 0
            ? CharacterName(new CharacterKey(key.AccountId, key.CharacterId))
            : accounts.Count > 1 ? _accounts?.Accounts.FirstOrDefault(account => account.Id == key.AccountId)?.Nickname ?? key.AccountId.ToString(CultureInfo.InvariantCulture) : null;

        return owner is null ? place : $"{place} ({owner})";
    }

    private bool IsOld(KnownStock stock)
    {
        return stock.Key.CharacterId is 0 && _time.GetUtcNow() - stock.At > _old;
    }

    private DateTimeOffset Local(DateTimeOffset at)
    {
        return TimeZoneInfo.ConvertTime(at, _time.LocalTimeZone);
    }

    private string Number(long number)
    {
        return number.ToString("N0", Localizer.Culture);
    }

    private string Signed(long number)
    {
        return number.ToString("+#,0;-#,0;0", Localizer.Culture);
    }
}
