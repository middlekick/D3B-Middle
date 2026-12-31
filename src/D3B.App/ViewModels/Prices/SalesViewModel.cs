using System.Collections.Immutable;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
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

    private readonly Localizer _localizer;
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
    public SalesViewModel(Localizer localizer)
    {
        _localizer = localizer;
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
            .Select(group => (group.Key.Advice, Count: group.Count(), Lot: group.MinBy(pair => pair.Lot.EndsAt).Lot))
            .OrderBy(alike => alike.Advice.Advice switch { LotAdvice.Lower => 0, LotAdvice.Abnormal => 1, LotAdvice.Wait => 2, LotAdvice.Cheapest => 3, _ => 4 })
            .ThenByDescending(alike => alike.Count * alike.Lot.Price)
            .ThenBy(alike => alike.Lot.ItemId)
            .ToList();
        var counts = advised.GroupBy(alike => alike.Advice.Advice).ToDictionary(group => group.Key, group => group.Sum(alike => alike.Count));

        LotCount = string.Join(" · ", new[] { LotAdvice.Lower, LotAdvice.Cheapest, LotAdvice.Unread }.Where(counts.ContainsKey).Select(advice => _localizer.Plural($"SalesCount{advice}", counts[advice])));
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
                    alike.Advice.Advice is LotAdvice.Lower);
            }),
        ];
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

    [RelayCommand]
    private void Show(string days)
    {
        Days = int.Parse(days, CultureInfo.InvariantCulture);
        Refresh(null, _server);
    }
}
