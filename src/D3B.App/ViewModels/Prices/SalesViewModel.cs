using System.Collections.Immutable;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.App.Hosting;
using D3B.App.Localization;
using D3B.App.ViewModels.Statistics;
using D3B.Bot.Ledgers;
using D3B.Bot.Prices;
using D3B.Bot.Stocks;
using D3B.Data;
using D3B.Data.Texts;
using D3B.Data.World;
using D3B.Storage.Accounts;
using D3B.Storage.Ledgers;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.App.ViewModels.Prices;

/// <summary>The owner's sales on a server: what waits for an answer, the lots on sale with an advice, and what was sold (D754 to D757).</summary>
internal sealed partial class SalesViewModel : ObservableObject
{
    // The figures count everything.
    private const int MostListed = 100;

    // Prices that moved: the first are those that change the most kamas.
    private const int MostMoves = 20;

    // Under it, a usual price would be a guess (D785).
    private const int LeastDays = 4;

    // What is usual is what the last week says.
    private const int UsualDays = 7;

    private readonly Localizer _localizer;
    private readonly AppPreferences? _preferences;
    private MarketWatch _watch = new();
    private StockBook? _stocks;
    private OperationBook? _operations;
    private PriceBook? _prices;
    private UnusualBook? _unusual;
    private AccountBook? _accounts;
    private GameTextFormatter? _says;
    private TimeProvider _time = TimeProvider.System;
    private int _server;
    private (int Stocks, int Operations, int Prices, ImmutableArray<UnusualOperation> Pending, int Server, int Days, long Hour, CultureInfo Culture)? _read;

    /// <summary>Gets what the bots left for their owner to agree to, on every server.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPending))]
    public partial IReadOnlyList<UnusualViewModel> Pending { get; private set; } = [];

    /// <summary>Gets the tab's title, with how many answers are waited for.</summary>
    [ObservableProperty]
    public partial string Title { get; private set; } = "";

    /// <summary>Gets the lots on sale, those whose price should be lowered first.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<SaleLotViewModel> Lots { get; private set; } = [];

    /// <summary>Gets how many lots should be lowered, are the cheapest, or were not read.</summary>
    [ObservableProperty]
    public partial string LotCount { get; private set; } = "";

    /// <summary>Gets what the player holds whose price left its usual one (D785).</summary>
    [ObservableProperty]
    public partial IReadOnlyList<PriceMoveViewModel> Moves { get; private set; } = [];

    /// <summary>Gets why no price shows as moving.</summary>
    [ObservableProperty]
    public partial string MovesNote { get; private set; } = "";

    /// <summary>Gets or sets how far a price must move to be told, in percent.</summary>
    [ObservableProperty]
    public partial decimal? LeastMove { get; set; }

    /// <summary>Gets or sets how many days a lot must wait to be told.</summary>
    [ObservableProperty]
    public partial decimal? LeastWait { get; set; }

    private MarketWatch Watch => _preferences?.Market ?? _watch;

    /// <summary>Gets each item sold, what brought the most first.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<LedgerRowViewModel> Sold { get; private set; } = [];

    /// <summary>Gets what the sales of the period brought, and what they cost.</summary>
    [ObservableProperty]
    public partial string SoldCount { get; private set; } = "";

    /// <summary>Gets how many days of sales show.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDay), nameof(IsWeek), nameof(IsMonth))]
    public partial int Days { get; private set; } = 1;

    /// <summary>Gets whether something waits for an answer.</summary>
    public bool HasPending => Pending.Count > 0;

    /// <summary>Gets whether a day of sales shows.</summary>
    public bool IsDay => Days is 1;

    /// <summary>Gets whether a week shows.</summary>
    public bool IsWeek => Days is 7;

    /// <summary>Gets whether a month shows.</summary>
    public bool IsMonth => Days is 30;

    /// <summary>Initializes a new instance of the <see cref="SalesViewModel"/> class.</summary>
    /// <param name="localizer">The app's texts.</param>
    /// <param name="preferences">What the app remembers, or <see langword="null"/> to remember nothing.</param>
    public SalesViewModel(Localizer localizer, AppPreferences? preferences = null)
    {
        _localizer = localizer;
        _preferences = preferences;
        LeastMove = Watch.Percent;
        LeastWait = Watch.Days;
        Title = localizer["Sales"];
    }

    /// <summary>Reads the sales again, once something changed.</summary>
    /// <param name="services">The host's services, once it runs.</param>
    /// <param name="server">The server whose sales show.</param>
    public void Refresh(IServiceProvider? services, int server)
    {
        if (services is not null && _stocks is null)
        {
            _stocks = services.GetService<StockBook>();
            _operations = services.GetService<OperationBook>();
            _prices = services.GetService<PriceBook>();
            _unusual = services.GetService<UnusualBook>();
            _accounts = services.GetService<AccountBook>();
            _time = services.GetService<TimeProvider>() ?? TimeProvider.System;
            _says = new GameTextFormatter(_localizer, services.GetService<GameWorld>(), services.GetService<GameTexts>(), services.GetService<GameTables>());
        }

        _server = server;

        var pending = _unusual?.Pending ?? [];
        var read = (_stocks?.Version ?? 0, _operations?.Version ?? 0, _prices?.Version ?? 0, pending, server, Days, _time.GetUtcNow().UtcTicks / TimeSpan.TicksPerHour, _localizer.Culture);

        if (_read == read)
            return;

        _read = read;
        Title = pending.Length > 0 ? _localizer.Format("SalesWaiting", pending.Length) : _localizer["Sales"];
        Pending = [.. pending.Reverse().Select(Asked)];
        ReadLots();
        ReadMoves();
        ReadSold();
    }

    private UnusualViewModel Asked(UnusualOperation operation)
    {
        var detail = string.Join(" · ", new[]
        {
            _localizer.Format(operation.IsSale ? "SalesAskSale" : "SalesAskPurchase", Number(operation.Price)),
            operation.Usual > 0 ? _localizer.Format("SalesUsual", Number(operation.Usual)) : _localizer["SalesNoUsual"],
            _accounts?.Find(operation.Character)?.Name ?? "",
            Local(operation.At).ToString("g", _localizer.Culture),
        }.Where(part => part.Length > 0));

        return new UnusualViewModel(Lot(operation.Quantity, operation.ItemId), detail, new RelayCommand(() => Answer(operation, true)), new RelayCommand(() => Answer(operation, false)));
    }

    private void Answer(UnusualOperation operation, bool isAgreed)
    {
        _unusual?.Answer(operation, isAgreed);
        Refresh(null, _server);
    }

    private void ReadLots()
    {
        var now = _time.GetUtcNow();
        var prices = _prices?.For(_server) ?? PriceSheet.Empty;
        var advised = (_stocks?.Lots.Values ?? []).Where(lot => lot.ServerId == _server)
            .Select(lot => (Lot: lot, Advice: LotAdvisor.Of(lot, prices, now)))
            .GroupBy(pair => (pair.Lot.ItemId, pair.Lot.Quantity, pair.Lot.Price, pair.Advice))
            .Select(group => (group.Key.Advice, Count: group.Count(), Lot: group.MinBy(pair => pair.Lot.EndsAt).Lot, Waiting: group.Count(pair => now - pair.Lot.PutAt >= TimeSpan.FromDays(Watch.Days))))
            .OrderBy(alike => alike.Advice.Advice switch { LotAdvice.Lower => 0, LotAdvice.Abnormal => 1, LotAdvice.Wait => 2, LotAdvice.Cheapest => 3, _ => 4 })
            .ThenByDescending(alike => alike.Waiting > 0)
            .ThenByDescending(alike => alike.Count * alike.Lot.Price)
            .ThenBy(alike => alike.Lot.ItemId)
            .ToList();
        var counts = advised.GroupBy(alike => alike.Advice.Advice).ToDictionary(group => group.Key, group => group.Sum(alike => alike.Count));

        var waiting = advised.Sum(alike => alike.Waiting);

        LotCount = string.Join(" · ", new[] { LotAdvice.Lower, LotAdvice.Cheapest, LotAdvice.Unread }.Where(counts.ContainsKey).Select(advice => _localizer.Plural($"SalesCount{advice}", counts[advice]))
            .Concat(waiting > 0 ? [_localizer.Plural("SalesCountWaiting", waiting)] : []));
        Lots =
        [
            .. advised.Take(MostListed).Select(alike =>
            {
                var left = Math.Max(0, (int)Math.Ceiling((alike.Lot.EndsAt - now).TotalDays));

                return new SaleLotViewModel(
                    alike.Count > 1 ? $"{_localizer.Plural("SalesLots", alike.Count)} · {Lot(alike.Lot.Quantity, alike.Lot.ItemId)}" : Lot(alike.Lot.Quantity, alike.Lot.ItemId),
                    $"{_localizer.Format("WealthPut", Local(alike.Lot.PutAt).ToString("d", _localizer.Culture))} · {(left is 0 ? _localizer["WealthEnded"] : _localizer.Plural("WealthLeft", left))}",
                    alike.Advice.Advice is LotAdvice.Lower ? _localizer.Format("SalesLower", Number(alike.Advice.Price), Number(alike.Advice.Tax))
                        : alike.Advice.Price > 0 ? _localizer.Format($"Sales{alike.Advice.Advice}", Number(alike.Advice.Price))
                        : _localizer[$"Sales{alike.Advice.Advice}"],
                    Number(alike.Lot.Price),
                    alike.Advice.Advice is LotAdvice.Lower)
                {
                    Waits = alike.Waiting > 0 ? _localizer.Plural("SalesWaits", (long)(now - alike.Lot.PutAt).TotalDays) : "",
                };
            }),
        ];
    }

    // What is held, in the bags as on sale: a price that moves elsewhere is no business of the player's.
    private void ReadMoves()
    {
        var held = (_stocks?.Stocks ?? []).Where(stock => stock.Key.ServerId == _server).SelectMany(stock => stock.Value.Items)
            .Concat((_stocks?.Lots.Values ?? []).Where(lot => lot.ServerId == _server).Select(lot => KeyValuePair.Create(lot.ItemId, (long)lot.Quantity)))
            .GroupBy(pair => pair.Key).Select(item => (Id: item.Key, Count: item.Sum(pair => pair.Value))).Where(item => item.Count > 0).ToList();
        var today = DateOnly.FromDateTime(Local(_time.GetUtcNow()).Date);
        var known = held.Select(item => (item.Id, item.Count, Days: (_prices?.AveragesOf(item.Id, _server) ?? []).Where(day => day.Price > 0).ToList()))
            .Where(item => item.Days.Count >= LeastDays && item.Days[^1].Day >= today.AddDays(-1)).ToList();

        Moves =
        [
            .. known.Select(item => (item.Id, item.Count, Now: item.Days[^1].Price, Usual: Median([.. item.Days.SkipLast(1).TakeLast(UsualDays).Select(day => day.Price)]), Days: Math.Min(UsualDays, item.Days.Count - 1)))
                .Where(item => Math.Abs(item.Now - item.Usual) * 100 >= item.Usual * Watch.Percent)
                .OrderByDescending(item => Math.Abs(item.Now - item.Usual) * item.Count).ThenBy(item => item.Id)
                .Take(MostMoves)
                .Select(item => new PriceMoveViewModel(Lot(item.Count, item.Id), _localizer.Format("SalesMoved", Number(item.Usual), Number(item.Now), item.Days), ((item.Now / (double)item.Usual) - 1).ToString("+0%;-0%;0%", _localizer.Culture), item.Now > item.Usual)),
        ];
        MovesNote = Moves.Count > 0 ? "" : known.Count > 0 ? _localizer["SalesMovedNone"] : _localizer.Format("SalesMovedUnknown", LeastDays);
    }

    private static long Median(long[] prices)
    {
        Array.Sort(prices);

        return prices[prices.Length / 2];
    }

    private void ReadSold()
    {
        var since = _time.GetUtcNow().AddDays(-Days);
        var made = (_operations?.Operations ?? []).Where(operation => operation.ServerId == _server && operation.At >= since && (operation.Nature is KamasNature.Sale or KamasNature.Unsold or KamasNature.SaleTax)).ToList();
        var sold = made.Where(operation => operation.Nature is KamasNature.Sale).ToList();
        var unsold = made.Count(operation => operation.Nature is KamasNature.Unsold);
        var tax = -made.Where(operation => operation.Nature is KamasNature.SaleTax).Sum(operation => operation.Amount);

        SoldCount = string.Join(" · ", new[]
        {
            _localizer.Plural("SalesSoldCount", sold.Count),
            _localizer.Format("SalesReceived", Number(sold.Sum(operation => operation.Amount))),
            tax > 0 ? _localizer.Format("SalesTax", Number(tax)) : "",
            unsold > 0 ? _localizer.Plural("SalesUnsoldCount", unsold) : "",
        }.Where(part => part.Length > 0));
        Sold =
        [
            .. made.Where(operation => operation is { Nature: not KamasNature.SaleTax, ItemId: not null }).GroupBy(operation => operation.ItemId!.Value)
                .Select(item => (Id: item.Key, Sold: item.Where(operation => operation.Nature is KamasNature.Sale).ToList(), Unsold: item.Count(operation => operation.Nature is KamasNature.Unsold)))
                .OrderByDescending(item => item.Sold.Sum(operation => operation.Amount)).ThenBy(item => item.Id)
                .Take(MostListed)
                .Select(item =>
                {
                    var (quantity, kamas) = (item.Sold.Sum(operation => operation.Quantity), item.Sold.Sum(operation => operation.Amount));
                    var details = new[]
                    {
                        item.Sold.Count > 0 ? _localizer.Plural("SalesSoldCount", item.Sold.Count) : "",
                        quantity > 0 ? _localizer.Format("SalesUnit", Number(kamas / quantity)) : "",
                        item.Sold.Count > 0 ? _localizer.Format("SalesLast", Local(item.Sold.Max(operation => operation.At)).ToString("g", _localizer.Culture)) : "",
                        item.Unsold > 0 ? _localizer.Plural("SalesUnsoldCount", item.Unsold) : "",
                    };

                    return new LedgerRowViewModel(quantity > 0 ? Lot(quantity, item.Id) : NameOf(item.Id), string.Join(" · ", details.Where(detail => detail.Length > 0)), Number(kamas), kamas > 0);
                }),
        ];
    }

    private string Lot(long quantity, int itemId)
    {
        return $"{Number(quantity)} × {NameOf(itemId)}";
    }

    private string NameOf(int itemId)
    {
        return _says?.Item(itemId) ?? itemId.ToString(_localizer.Culture);
    }

    private DateTimeOffset Local(DateTimeOffset at)
    {
        return TimeZoneInfo.ConvertTime(at, _time.LocalTimeZone);
    }

    private string Number(long number)
    {
        return number.ToString("N0", _localizer.Culture);
    }

    private void Keep(MarketWatch watch)
    {
        if (watch == Watch)
            return;

        _watch = watch;
        _preferences?.RememberMarket(watch);
        _read = null;
        Refresh(null, _server);
    }

    partial void OnLeastMoveChanged(decimal? value)
    {
        if (value is { } percent)
            Keep(Watch with { Percent = (int)percent });
    }

    partial void OnLeastWaitChanged(decimal? value)
    {
        if (value is { } days)
            Keep(Watch with { Days = (int)days });
    }

    [RelayCommand]
    private void Show(string days)
    {
        Days = int.Parse(days, CultureInfo.InvariantCulture);
        Refresh(null, _server);
    }
}
