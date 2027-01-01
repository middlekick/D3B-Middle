using System.Collections.Frozen;
using System.Collections.Immutable;
using Avalonia.Controls;
using Avalonia.Headless;
using D3B.App.Localization;
using D3B.App.Tests.Views;
using D3B.App.ViewModels.Prices;
using D3B.App.Views;
using D3B.Bot.Characters;
using D3B.Bot.Ledgers;
using D3B.Bot.Prices;
using D3B.Bot.Stocks;
using D3B.Data.Tests;
using D3B.Storage;
using D3B.Storage.Ledgers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace D3B.App.Tests.ViewModels.Prices;

/// <summary>The owner's sales and an item's price over time (D754 to D757).</summary>
public sealed class SalesViewModelTests : IDisposable
{
    private const int Ash = 303;
    private const int Bread = 468;
    private const int Here = 291;

    private static readonly DateTimeOffset _now = new(2026, 12, 31, 20, 0, 0, TimeSpan.Zero);

    private readonly TemporaryDirectory _directory = new();
    private readonly StockBook _stocks = new();
    private readonly PriceBook _prices = new();
    private readonly UnusualBook _unusual;
    private readonly OperationBook _operations;
    private readonly FakeTimeProvider _time = new(_now);

    public SalesViewModelTests()
    {
        _unusual = new UnusualBook(_time);
        _operations = new OperationBook(new Contexts(_directory.Combine("sales.db")));
        _prices.Learn(new DateOnly(2026, 12, 31), new Dictionary<int, long> { [Ash] = 100, [Bread] = 10 }.ToFrozenDictionary(), Here);
        _prices.RememberMarket(new Dictionary<int, MarketPrice> { [Ash] = new(_now, [90, 800, 0, 0]) }, Here);
    }

    public void Dispose()
    {
        _directory.Dispose();
    }

    private static string Plain(string text)
    {
        return text.Replace('\u202F', ' ').Replace('\u00A0', ' ');
    }

    private static KeptOperation Sold(int id, int item, long quantity, long amount, double daysAgo, KamasNature nature = KamasNature.Sale, int server = Here)
    {
        return new KeptOperation { Id = id, Key = $"{id}", At = _now.AddDays(-daysAgo), AccountId = 1, CharacterId = 1, ServerId = server, Nature = nature, ItemId = item, Quantity = quantity, Amount = amount };
    }

    private SalesViewModel Page()
    {
        for (var uid = 1; uid <= 3; uid++)
            _stocks.Put(new KnownLot(1, uid, Here, 1_261, Ash, 10, 1_000, _now.AddDays(uid), _now));

        _stocks.Put(new KnownLot(1, 4, Here, 1_261, Bread, 100, 900, _now.AddDays(20), _now));
        _stocks.Put(new KnownLot(1, 5, 293, 1_261, Bread, 100, 900, _now.AddDays(20), _now));
        _unusual.Confirms(new UnusualOperation(true, Here, new CharacterKey(1, 1), Bread, 100, 90, 1_000, _now));
        _operations.Show([Sold(1, Ash, 10, 950, 0.1), Sold(2, Ash, 10, 1_050, 0.2), Sold(3, Bread, 100, 800, 3), Sold(4, Bread, 100, 0, 0.3, KamasNature.Unsold), Sold(5, Ash, 10, -40, 0.4, KamasNature.SaleTax), Sold(6, Ash, 1, 9_999, 0.1, server: 293)]);

        var page = new SalesViewModel(new Localizer(Localizer.French));

        page.Refresh(new ServiceCollection().AddSingleton(_stocks).AddSingleton(_prices).AddSingleton(_unusual).AddSingleton(_operations).AddSingleton<TimeProvider>(_time).BuildServiceProvider(), Here);

        return page;
    }

    [Fact]
    public void TheLotsToLowerComeFirstAndOnlyWhatTheGameToldSoldCounts()
    {
        var page = Page();

        Assert.Equal("3 à baisser · 1 au prix non relevé · 4 en vente depuis longtemps", page.LotCount);
        Assert.Equal((true, "1 000"), (page.Lots[0].IsLower, Plain(page.Lots[0].Amount)));
        Assert.StartsWith("3 lots · 10 × ", page.Lots[0].Name, StringComparison.Ordinal);
        Assert.Contains("le moins cher est à 800. Changer le prix coûte 16 de taxe", page.Lots[0].Advice, StringComparison.Ordinal);
        Assert.Equal(2, page.Lots.Count);

        Assert.Equal("2 lots vendus · 2 000 kamas encaissés · 40 de taxes · 1 revenu invendu", Plain(page.SoldCount));
        Assert.Equal(["2 000", "0"], page.Sold.Select(row => Plain(row.Amount)));
        Assert.Contains("100 l'unité", page.Sold[0].Detail, StringComparison.Ordinal);
        page.ShowCommand.Execute("7");
        Assert.StartsWith("3 lots vendus · 2 800", Plain(page.SoldCount), StringComparison.Ordinal);
    }

    [Fact]
    public void OnlyWhatIsHeldAndReadOnEnoughDaysIsSaidToMove()
    {
        // The ash was worth 60 for four days, then 100: the bread, as dear as ever.
        for (var day = 27; day <= 30; day++)
            _prices.Remember(new DateOnly(2026, 12, day), new Dictionary<int, long> { [Ash] = 60, [Bread] = 10, [999] = day }.ToFrozenDictionary(), Here);

        var page = Page();
        var move = Assert.Single(page.Moves);

        Assert.Equal(("+67%", true), (Plain(move.Change), move.IsUp));
        Assert.StartsWith("30 × ", move.Name, StringComparison.Ordinal);
        Assert.Equal("60 d’habitude, 100 maintenant, d’après 4 jours précédents", Plain(move.Detail));

        page.LeastMove = 80;
        Assert.Equal((0, "Rien de ce que tu possèdes n’a bougé autant."), (page.Moves.Count, page.MovesNote));
    }

    [Fact]
    public void ALotThatWaitsIsToldFromTheDaysChosenAndAPriceReadOnceNeverMoves()
    {
        var page = Page();

        Assert.Equal((0, true), (page.Moves.Count, page.MovesNote.StartsWith("Pas assez de relevés", StringComparison.Ordinal)));

        // Put on sale for 28 days, the three lots of ash end within three.
        Assert.Equal("En vente depuis 27 jours", page.Lots[0].Waits);
        Assert.Equal("En vente depuis 8 jours", page.Lots[1].Waits);
        page.LeastWait = 20;
        Assert.Equal("", page.Lots[1].Waits);
        Assert.Contains("3 en vente depuis longtemps", page.LotCount, StringComparison.Ordinal);
    }

    [Fact]
    public void AnAnswerLeavesTheListAndReachesTheBots()
    {
        var page = Page();

        Assert.Equal("Mes ventes (1 à confirmer)", page.Title);

        var asked = Assert.Single(page.Pending);

        Assert.Contains("vente à 90 kamas · vaut 1 000 d'habitude", Plain(asked.Detail), StringComparison.Ordinal);
        asked.AgreeCommand.Execute(null);
        Assert.Equal((0, "Mes ventes"), (page.Pending.Count, page.Title));
        Assert.True(_unusual.Confirms(new UnusualOperation(true, Here, new CharacterKey(1, 2), Bread, 100, 95, 1_000, _now)));
    }

    // Twenty times the average is left out of every figure and of the curve.
    [Fact]
    public async Task AnItemsHistoryLeavesOutThePricesNobodyWouldPay()
    {
        var now = _now.DateTime;
        var history = History(now);

        await history.Loading;

        var (one, ten) = (history.Rows[0], history.Rows[1]);

        Assert.Equal(("Par 1", "120", "110 (min. 100)", "110 (min. 100)", "140 (min. 100)"), (one.Lot, one.Last, one.Day, one.Week, one.Month));
        Assert.Equal(("Par 10", "–"), (ten.Lot, ten.Day));
        Assert.Equal(2, history.Rows.Count);
        Assert.Equal("5 relevés en 30 jours", history.Trust);

        // Over the week the lot of ten is the cheapest read, at 90 each.
        Assert.Equal((3, "90", "120"), (history.Points.Count, history.Least, history.Most));
        history.ShowCommand.Execute("1");
        Assert.Equal((2, true, "100"), (history.Points.Count, history.IsDay, history.Least));
        Assert.Equal((0, 1), (history.Points[0].Y, history.Points[1].Y));
    }

    [Fact]
    public async Task ThePagesHoldInEveryLanguage()
    {
        var page = Page();
        var cut = await HeadlessUnitTestSession.GetOrStartForAssembly(typeof(SalesViewModelTests).Assembly).Dispatch(
            async () =>
            {
                var cut = new List<string>();

                foreach (var culture in new[] { Localizer.English, Localizer.French, Localizer.Spanish })
                {
                    Localizer.Instance.Use(culture);

                    var sales = new SalesView { DataContext = new SalesViewModel(Localizer.Instance) };

                    ((SalesViewModel)sales.DataContext).Refresh(new ServiceCollection().AddSingleton(_stocks).AddSingleton(_prices).AddSingleton(_unusual).AddSingleton(_operations).AddSingleton<TimeProvider>(_time).BuildServiceProvider(), Here);

                    var history = History(_now.DateTime, Localizer.Instance);

                    await history.Loading;

                    foreach (var (view, name) in new (Control, string)[] { (sales, "sales"), (new PriceHistoryView { DataContext = history }, "price-history") })
                    {
                        var window = new Window { Content = view };

                        window.Show();
                        cut.AddRange(Layouts.Cut(window, view, $"{name}-{culture.TwoLetterISOLanguageName}"));
                        window.Close();
                    }
                }

                Localizer.Instance.Use(Localizer.English);

                return cut;
            },
            TestContext.Current.CancellationToken);

        Assert.Empty(cut);
        Assert.NotEmpty(page.Lots);
    }

    private static PriceHistoryViewModel History(DateTime now, Localizer? localizer = null)
    {
        IReadOnlyList<(DateTime, ImmutableArray<long>)> readings =
        [
            (now.AddDays(-40), [1, 0, 0, 0]),
            (now.AddDays(-20), [200, 0, 0, 0]),
            (now.AddDays(-3), [0, 900, 0, 0]),
            (now.AddHours(-9), [2_000, 0, 0, 0]),
            (now.AddHours(-5), [100, 0, 0, 0]),
            (now.AddHours(-1), [120, 0, 0, 0]),
        ];

        return new PriceHistoryViewModel(localizer ?? new Localizer(Localizer.French), "Ash", [(DateOnly.FromDateTime(now).AddDays(-2), 100), (DateOnly.FromDateTime(now), 100)], () => Task.FromResult(readings), now);
    }

    private sealed class Contexts : IDbContextFactory<StorageContext>
    {
        private readonly string _path;

        public Contexts(string path)
        {
            _path = path;
        }

        public StorageContext CreateDbContext()
        {
            return new StorageContext(new DbContextOptionsBuilder<StorageContext>().UseSqlite($"Data Source={_path};Pooling=False").Options);
        }
    }
}
