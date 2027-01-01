using System.Collections.Immutable;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.App.Localization;
using D3B.Bot.Dungeons;
using D3B.Bot.Fights;
using D3B.Bot.Ledgers;
using D3B.Bot.Localization;
using D3B.Bot.Prices;
using D3B.Bot.Stocks;
using D3B.Data;
using D3B.Data.Dungeons;
using D3B.Data.Texts;
using D3B.Data.World;
using D3B.Storage.Accounts;
using D3B.Storage.Ledgers;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.App.ViewModels.Prices;

/// <summary>The dungeons as D3B measured them: the tries, the way through, what each brings (D774 to D776).</summary>
internal sealed partial class DungeonsViewModel : ObservableObject
{
    /// <summary>Those tried.</summary>
    public const string Played = nameof(Played);

    /// <summary>Those gone through without a detour.</summary>
    public const string Simple = nameof(Simple);

    /// <summary>Every dungeon.</summary>
    public const string Every = nameof(Every);

    // The figures count every try.
    private const int MostTries = 10;

    private const int HighestLevel = 200;

    private readonly Localizer _localizer;
    private DungeonPasses? _passes;
    private OperationBook? _operations;
    private StockBook? _stocks;
    private PriceBook? _prices;
    private AccountBook? _accounts;
    private GameTables? _tables;
    private GameTextFormatter? _says;
    private TimeProvider _time = TimeProvider.System;
    private int _server;
    private (ImmutableDictionary<Guid, DungeonPass> Passes, int Operations, int Stocks, int Prices, int Server, string Shown, decimal? Least, decimal? Most, CultureInfo Culture)? _read;

    /// <summary>Gets the dungeons shown.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<DungeonRowViewModel> Rows { get; private set; } = [];

    /// <summary>Gets which dungeons show.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPlayed), nameof(IsSimple), nameof(IsEvery))]
    public partial string Shown { get; private set; } = Played;

    /// <summary>Gets or sets the least level shown.</summary>
    [ObservableProperty]
    public partial decimal? LeastLevel { get; set; } = 1;

    /// <summary>Gets or sets the highest level shown.</summary>
    [ObservableProperty]
    public partial decimal? MostLevel { get; set; } = HighestLevel;

    /// <summary>Gets whether those tried show.</summary>
    public bool IsPlayed => Shown is Played;

    /// <summary>Gets whether the simple ones show.</summary>
    public bool IsSimple => Shown is Simple;

    /// <summary>Gets whether every dungeon shows.</summary>
    public bool IsEvery => Shown is Every;

    /// <summary>Initializes a new instance of the <see cref="DungeonsViewModel"/> class.</summary>
    /// <param name="localizer">The interface's texts.</param>
    public DungeonsViewModel(Localizer localizer)
    {
        _localizer = localizer;
    }

    /// <summary>Reads the tries again when something changed.</summary>
    /// <param name="services">The host's services, once it runs.</param>
    /// <param name="server">The server shown.</param>
    public void Refresh(IServiceProvider? services, int server)
    {
        if (services is not null && _passes is null)
        {
            _passes = services.GetService<DungeonPasses>();
            _operations = services.GetService<OperationBook>();
            _stocks = services.GetService<StockBook>();
            _prices = services.GetService<PriceBook>();
            _accounts = services.GetService<AccountBook>();
            _tables = services.GetService<GameTables>();
            _time = services.GetService<TimeProvider>() ?? TimeProvider.System;
            _says = new GameTextFormatter(_localizer, services.GetService<GameWorld>(), services.GetService<GameTexts>(), _tables);
        }

        _server = server;

        if (_passes is null || _tables is null)
            return;

        var read = (_passes.All, _operations?.Version ?? 0, _stocks?.Version ?? 0, _prices?.Version ?? 0, server, Shown, LeastLevel, MostLevel, _localizer.Culture);

        if (_read == read)
            return;

        _read = read;

        var open = Rows.Where(row => row.IsOpen).Select(row => row.Id).ToHashSet();
        var here = _passes.All.Values.Where(pass => pass.ServerId == server).ToList();
        var byDungeon = here.ToLookup(pass => pass.DungeonId);
        var (least, most) = ((int)(LeastLevel ?? 1), (int)(MostLevel ?? HighestLevel));

        Rows =
        [
            .. _tables.Dungeons.Dungeons.ToArray()
                .Where(dungeon => dungeon.OptimalLevel >= least && dungeon.OptimalLevel <= most)
                .Select(dungeon => (Dungeon: dungeon, Passes: byDungeon[dungeon.Id].ToList()))
                .Select(known => (known.Dungeon, known.Passes, Route: DungeonPasses.RouteOf(known.Passes)))
                .Where(known => IsEvery || (IsSimple ? known.Route is DungeonRoute.Simple : known.Passes.Count > 0))
                .OrderByDescending(known => known.Passes.Count > 0)
                .ThenBy(known => known.Dungeon.OptimalLevel)
                .ThenBy(known => known.Dungeon.Id)
                .Select(known => Row(known.Dungeon, known.Passes, known.Route, here, open.Contains(known.Dungeon.Id))),
        ];
    }

    private DungeonRowViewModel Row(Dungeon dungeon, List<DungeonPass> passes, DungeonRoute route, List<DungeonPass> here, bool isOpen)
    {
        var prices = _prices?.For(_server) ?? PriceSheet.Empty;
        var souls = passes.SelectMany(pass => pass.SoulItems).Distinct().ToDictionary(item => item, item => SalesOf(item, dungeon.Id, here));
        var balance = DungeonBalance.Of(passes, prices, item => souls[item] is { Count: > 0 } sold ? sold.Sum(sale => sale.Amount) / Math.Max(1, sold.Sum(sale => sale.Quantity)) : null);
        var net = balance.NetPerTry;

        return new DungeonRowViewModel
        {
            Id = dungeon.Id,
            Name = _localizer.Format("DungeonsNamed", _says!.Name(new GameTextValue(GameTextKind.Named, dungeon.NameId)), dungeon.OptimalLevel),
            Route = _localizer[$"DungeonsRoute{route}"],
            IsSimple = route is DungeonRoute.Simple,
            IsStuck = route is DungeonRoute.Stuck,
            Tries = Tries(passes, balance),
            Balance = balance.Counted is 0 ? "" : Joined(
                _localizer.Format("DungeonsLoot", Number(balance.Loot)),
                balance.Keys > 0 ? _localizer.Format("DungeonsKeys", Number(balance.Keys)) : "",
                balance.Stones > 0 ? _localizer.Format("DungeonsStones", Number(balance.Stones)) : "",
                balance.UnpricedLoot > 0 ? _localizer.Plural("DungeonsUnpricedLoot", balance.UnpricedLoot) : ""),
            Souls = balance.Captures > 0 ? Joined([_localizer.Plural("DungeonsCaptures", balance.Captures), .. souls.Select(item => Sold(item.Key, item.Value, passes))]) : "",
            Net = balance.Tries is 0 ? "" : net is { } each ? _localizer.Format("DungeonsNet", Signed(each)) : _localizer["DungeonsNetUnknown"],
            Missing = balance.Tries is 0 || net is not null ? "" : Missing(balance),
            IsGain = net > 0,
            Last = [.. passes.OrderByDescending(pass => pass.StartedAt).Take(MostTries).Select(pass => Try(pass, prices))],
            IsOpen = isOpen,
        };
    }

    private string Tries(List<DungeonPass> passes, DungeonBalance balance)
    {
        if (passes.Count is 0)
            return _localizer["DungeonsNeverTried"];

        var ends = passes.CountBy(pass => pass.End).ToDictionary();
        var toBoss = passes.Count(pass => pass.IsLostToBoss);

        return Joined(
        [
            _localizer.Plural("DungeonsTries", passes.Count),
            .. new[] { DungeonPassEnd.Done, DungeonPassEnd.Lost, DungeonPassEnd.Rooms, DungeonPassEnd.Door, DungeonPassEnd.Open }.Where(ends.ContainsKey).Select(end => _localizer.Plural($"DungeonsCount{end}", ends[end])),
            toBoss > 0 ? _localizer.Plural("DungeonsToBoss", toBoss) : "",
            balance.Lasts is { } lasts ? _localizer.Format("DungeonsLasts", Time(lasts)) : "",
        ]);
    }

    private string Missing(DungeonBalance balance)
    {
        return balance.Counted is 0 ? _localizer["DungeonsMissingStart"]
            : balance.Unpriced.Count > 0 ? _localizer.Format("DungeonsMissingPrice", string.Join(", ", balance.Unpriced.Select(_says!.Item)))
            : _localizer.Format("DungeonsMissingSale", Signed(balance.Known / balance.Counted));
    }

    // What the game told sold after the first capture. An item says nothing of the soul it holds: it counts when one dungeon alone gave some.
    private List<KeptOperation>? SalesOf(int item, int dungeonId, List<DungeonPass> here)
    {
        var filled = here.Where(pass => pass.SoulItems.Contains(item)).ToList();

        if (filled.Exists(pass => pass.DungeonId != dungeonId))
            return null;

        var since = filled.Min(pass => pass.LastAt);

        return [.. (_operations?.Operations ?? []).Where(operation => operation.ServerId == _server && operation.Nature is KamasNature.Sale && operation.ItemId == item && operation.At >= since).OrderBy(operation => operation.At)];
    }

    private string Sold(int item, List<KeptOperation>? sales, List<DungeonPass> passes)
    {
        var asked = (_stocks?.Lots.Values ?? []).Where(lot => lot.ServerId == _server && lot.ItemId == item).ToList();
        var onSale = asked.Count > 0 ? _localizer.Format("DungeonsOnSale", asked.Count, Number(asked.Sum(lot => lot.Price) / asked.Count)) : "";

        if (sales is null)
            return Joined(_localizer["DungeonsSoulShared"], onSale);

        if (sales.Count is 0)
            return Joined(_localizer["DungeonsNoSale"], onSale);

        var delay = sales[0].At - passes.Where(pass => pass.SoulItems.Contains(item) && pass.LastAt <= sales[0].At).Max(pass => pass.LastAt);

        return Joined(_localizer.Format("DungeonsSold", sales.Count, Number(sales.Sum(sale => sale.Amount) / sales.Count), Time(delay)), onSale);
    }

    private DungeonTryViewModel Try(DungeonPass pass, PriceSheet prices)
    {
        var stones = pass.Spent.Where(pair => SoulCapture.Stones.ContainsKey(pair.Key)).Sum(pair => pair.Value);
        var keys = pass.Spent.Where(pair => !SoulCapture.Stones.ContainsKey(pair.Key)).Select(pair => $"{Number(pair.Value)} × {_says!.Item(pair.Key)}");
        var room = $"{Math.Min(pass.Won + 1, Math.Max(pass.Rooms, 1))}/{pass.Rooms}";
        var why = pass.Reason is { } reason ? _says!.Say(reason) : "";
        var where = pass.StoppedOn is { } map ? _says!.Name(new GameTextValue(GameTextKind.Map, map)) : "";

        return new DungeonTryViewModel(
            Joined(Local(pass.StartedAt).ToString("g", _localizer.Culture), _accounts?.Find(pass.Character)?.Name ?? "", _localizer[$"DungeonsEnd{pass.End}"]),
            pass.End is DungeonPassEnd.Door ? "" : Joined(
                _localizer.Format("DungeonsRooms", pass.Won, pass.Rooms),
                pass.Lasted is { } lasted ? Time(lasted) : "",
                _localizer.Format("DungeonsLoot", Number(pass.Kamas + prices.WorthOf(pass.Items))),
                string.Join(", ", keys),
                DungeonBalance.CapturesOf(pass) is > 0 and var filled ? _localizer.Plural("DungeonsCaptures", filled) : "",
                pass.Achievements > 0 ? _localizer.Plural("DungeonsAchievements", pass.Achievements) : "",
                pass.Party > 1 ? _localizer.Format("DungeonsParty", pass.Party) : ""),
            Joined(
                pass.End switch
                {
                    DungeonPassEnd.Door => _localizer.Format("DungeonsStopDoor", why),
                    DungeonPassEnd.Rooms => _localizer.Format("DungeonsStopRooms", where, why),
                    DungeonPassEnd.Lost => _localizer.Format(pass.IsLostToBoss ? "DungeonsStopBoss" : "DungeonsStopLost", room),
                    _ => "",
                },
                stones > 0 && pass.Souls.IsEmpty ? _localizer["DungeonsStopCapture"] : ""));
    }

    private static string Joined(params IEnumerable<string> parts)
    {
        return string.Join(" · ", parts.Where(part => part.Length > 0));
    }

    private static string Time(TimeSpan time)
    {
        return time.TotalHours >= 1 ? $"{(int)time.TotalHours} h {time.Minutes:00}" : $"{Math.Max(1, (int)Math.Round(time.TotalMinutes))} min";
    }

    private DateTimeOffset Local(DateTimeOffset at)
    {
        return TimeZoneInfo.ConvertTime(at, _time.LocalTimeZone);
    }

    private string Number(long number)
    {
        return number.ToString("N0", _localizer.Culture);
    }

    private string Signed(long number)
    {
        return number > 0 ? $"+{Number(number)}" : Number(number);
    }

    partial void OnLeastLevelChanged(decimal? value)
    {
        Refresh(null, _server);
    }

    partial void OnMostLevelChanged(decimal? value)
    {
        Refresh(null, _server);
    }

    [RelayCommand]
    private void Show(string shown)
    {
        Shown = shown;
        Refresh(null, _server);
    }
}
