using System.Collections.Frozen;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D3B.App.Localization;
using D3B.App.Tests.Views;
using D3B.App.ViewModels.Statistics;
using D3B.App.ViewModels.Stocks;
using D3B.App.Views;
using D3B.Bot.Prices;
using D3B.Bot.Stocks;
using D3B.Data.Tests;
using D3B.Storage;
using D3B.Storage.Stocks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace D3B.App.Tests.ViewModels.Stocks;

/// <summary>The page of what is owned, by server (D749).</summary>
public sealed class WealthViewModelTests : IDisposable
{
    private const int Ash = 303;
    private const int Unpriced = 999;
    private const int Here = 291;
    private const int There = 293;

    private static readonly DateTimeOffset _now = new(2026, 12, 31, 20, 0, 0, TimeSpan.Zero);

    private readonly StockBook _book = new();
    private readonly WealthBook _days = new();
    private readonly PriceBook _prices = new();
    private readonly FakeTimeProvider _time = new(_now);
    private readonly TemporaryDirectory _directory = new();
    private readonly StockGuard _guard;
    private readonly StockRuleBook _rules;

    public WealthViewModelTests()
    {
        _guard = new StockGuard(_book, _ => 0, _time);
        _rules = new StockRuleBook(new Contexts(_directory.Combine("rules.db")), _guard, NullLogger<StockRuleBook>.Instance);
        _prices.Learn(new DateOnly(2026, 12, 31), new Dictionary<int, long> { [Ash] = 100 }.ToFrozenDictionary(), Here);
    }

    public void Dispose()
    {
        _rules.Dispose();
        _directory.Dispose();
    }

    private static string Plain(string text)
    {
        return text.Replace('\u202F', ' ').Replace('\u00A0', ' ');
    }

    private void Holds(StockPlace place, long? kamas, long ashes, int server = Here, long account = 1, long character = 0, double daysAgo = 0)
    {
        _book.Hold(new KnownStock(new StockKey(place, account, server, character), new Dictionary<int, long> { [Ash] = ashes, [Unpriced] = 1 }.ToFrozenDictionary(), kamas, _now.AddDays(-daysAgo)));
    }

    private WealthViewModel Page()
    {
        var page = new WealthViewModel(new Localizer(Localizer.French));

        page.Refresh(new ServiceCollection().AddSingleton(_book).AddSingleton(_days).AddSingleton(_prices).AddSingleton(_guard).AddSingleton(_rules).AddSingleton<TimeProvider>(_time).BuildServiceProvider());

        return page;
    }

    [Fact]
    public void AServerIsCountedAloneItsSharedPlacesOnceAndWhatWasNeverOpenedSaidUnknown()
    {
        // Two characters of one account, one bank; another server aside.
        Holds(StockPlace.Bags, 50, 1, character: 1);
        Holds(StockPlace.Bags, 70, 2, character: 2);
        Holds(StockPlace.Bank, 1_000, 10, daysAgo: 9);
        Holds(StockPlace.GuildChest, 5_000, 500);
        Holds(StockPlace.Bank, 9_999, 99, There, daysAgo: 1);
        _book.Put(new KnownLot(1, 1, Here, 1_261, Ash, 100, 20_000, _now.AddDays(3), _now));

        var page = Page();

        Assert.Equal(["12 420", "1 120", "1 300", "10 000"], page.Tiles.Select(tile => Plain(tile.Value)));
        Assert.Equal("1 emplacement jamais ouvert : inconnu, pas vide · 1 emplacement non revu depuis plus de 7 jours", page.Notes);
        Assert.Equal("inconnu", page.Places.Single(place => place.Name is "Havre-sac").Amount);
        Assert.EndsWith("ancien : à rouvrir", page.Places.Single(place => place.Name is "Banque").Detail, StringComparison.Ordinal);
        Assert.Contains("pas compté", page.Places.Single(place => place.Name is "Coffre de guilde").Detail, StringComparison.Ordinal);

        var ash = Assert.Single(page.Items, item => item.Name.Contains($"{Ash}", StringComparison.Ordinal));

        Assert.Equal(("113", "Sac (1) 1 · Sac (2) 2 · Banque 10 (22/12/2026) · En vente 100", "11 300 kamas (100 l'unité)"), (ash.Count, ash.Places, Plain(ash.Worth)));
        Assert.Contains("encore 3 jours", Assert.Single(page.Lots).Detail, StringComparison.Ordinal);
        Assert.Equal("1 lot · environ 400 kamas de taxe payés", page.LotCount);

        page.Query = $"{Unpriced}";
        Assert.Equal("prix inconnu", Assert.Single(page.Items).Worth);

        page.Server = page.Servers.Single(server => server.Key == $"{There}");
        Assert.Equal("9 999", Plain(page.Tiles[1].Value));
        Assert.Empty(page.Lots);
    }

    [Fact]
    public void ADayShowsWhatWasReallyGained()
    {
        Holds(StockPlace.Bank, 1_000, 10);
        _days.Show([new KeptWealth { Day = new(2026, 12, 30), ServerId = Here, Kamas = 10 }, new KeptWealth { Day = new(2026, 12, 31), ServerId = Here, Kamas = 1_000, Change = 990, PriceEffect = 500, Found = 600 }]);

        var page = Page();

        Assert.Equal(["-110", "premier jour"], page.Days.Select(day => day.Amount));
        Assert.Equal((true, "1 000 · prix +500 · découvert +600"), (page.Days[0].IsLoss, Plain(page.Days[0].Detail)));
    }

    [Fact]
    public async Task ThePageHoldsAtEachSizeAndInEachLanguage()
    {
        foreach (var account in new[] { 1, 2 })
        {
            Holds(StockPlace.Bank, 987_654_321, 1_234_567, account: account, daysAgo: 30);
            Holds(StockPlace.Bags, 123_456_789, 10_000, account: account, character: account * 10);
            Holds(StockPlace.Worn, null, 1, account: account, character: account * 10);
        }

        Holds(StockPlace.GuildChest, 987_654_321, 1_234_567);
        Holds(StockPlace.Bank, 1, 1, There, daysAgo: 1);
        _book.Put(new KnownLot(1, 1, Here, 1_261, Ash, 1_000, 987_654_321, _now.AddDays(20), _now));
        _days.Show([new KeptWealth { Day = new(2026, 12, 31), ServerId = Here, Kamas = 9_876_543_210, Change = 990_000_000, PriceEffect = 500_000_000, Found = -600_000_000 }]);

        foreach (var use in new[] { StockUse.Craft, StockUse.Quest })
            await _rules.AddAsync(new StockRule(StockRuleKind.Reserve, Ash, 0, Here, 0, 1_000_000, use, null, _now));

        await _rules.AddAsync(new StockRule(StockRuleKind.Protect, Unpriced, 0, Here, 10, 0, StockUse.Other, null, _now));

        var page = Page();
        var cut = await HeadlessUnitTestSession.GetOrStartForAssembly(typeof(WealthViewModelTests).Assembly).Dispatch(
            () =>
            {
                var cut = new List<string>();
                var view = new WealthView { DataContext = page };
                var window = new Window { Content = view };

                window.Show();

                // The lock's menu is one for every row: it shows the row's own editor, and its button adds the rule.
                var open = view.GetVisualDescendants().OfType<Button>().First(button => button.Flyout is not null);

                open.Flyout!.ShowAt(open);
                Dispatcher.UIThread.RunJobs();

                var form = (Control)((Flyout)open.Flyout).Content!;
                var button = form.GetLogicalDescendants().OfType<Button>().Last(button => button.Command is not null);

                Assert.Same((open.DataContext as WealthItemViewModel)!.Editor!.AddCommand, button.Command);
                open.Flyout.Hide();

                foreach (var culture in new[] { Localizer.English, Localizer.French, Localizer.Spanish })
                {
                    page.Localizer.Use(culture);
                    Localizer.Instance.Use(culture);
                    page.Refresh(null);
                    Assert.Equal($"{Here}", (view.FindControl<ComboBox>("Servers")!.SelectedItem as StatisticsOptionViewModel)?.Key);
                    cut.AddRange(Layouts.Cut(window, view, $"wealth-{culture.TwoLetterISOLanguageName}"));
                }

                Localizer.Instance.Use(Localizer.English);
                window.Close();

                return cut;
            },
            TestContext.Current.CancellationToken);

        Assert.Empty(cut);
    }

    // D750: 113 held, of which 100 on sale: 13 can leave, 5 of them reserved for the crafts and 2 kept.
    [Fact]
    public async Task ARuleMadeFromAnItemsRowHoldsAtOnceAndIsReleasedFromTheList()
    {
        Holds(StockPlace.Bags, 50, 13, character: 1);

        var page = Page();
        var editor = page.Items.Single(item => item.Name.Contains($"{Ash}", StringComparison.Ordinal)).Editor!;

        editor.Kind = editor.Kinds.Single(kind => kind.Key == nameof(StockRuleKind.Reserve));
        editor.Quantity = 5;
        await editor.AddCommand.ExecuteAsync(null);
        editor.Kind = editor.Kinds.Single(kind => kind.Key == nameof(StockRuleKind.Keep));
        editor.Quantity = 2;
        editor.Place = editor.Places.Single(place => place.Name is "Sur tous les serveurs");
        await editor.AddCommand.ExecuteAsync(null);

        Assert.Equal([(StockRuleKind.Reserve, Here, 5L, StockUse.Craft, _now), (StockRuleKind.Keep, 0, 2L, StockUse.Other, _now)], _guard.Rules.Select(rule => (rule.Kind, rule.ServerId, rule.Quantity, rule.Use, rule.CreatedAt)));
        Assert.Equal("5 réservés · 2 gardés · 6 disponibles", page.Items.Single(item => item.Name.Contains($"{Ash}", StringComparison.Ordinal)).HeldBack);
        Assert.Equal(["5 réservés (pour les fabrications) · 31/12/2026", "2 gardés · Sur tous les serveurs · 31/12/2026"], page.Rules.Select(rule => rule.Detail));

        page.Rules[0].ReleaseCommand.Execute(null);
        await Task.Run(() => SpinWait.SpinUntil(() => _guard.Rules.Length is 1, TimeSpan.FromSeconds(10)), TestContext.Current.CancellationToken);

        Assert.Equal(StockRuleKind.Keep, Assert.Single(_guard.Rules).Kind);
        Assert.False(page.IsUnwritten);
    }

    private sealed class Contexts : IDbContextFactory<StorageContext>
    {
        private readonly string _path;

        public Contexts(string path)
        {
            _path = path;

            using var context = CreateDbContext();

            context.Database.EnsureCreated();
        }

        public StorageContext CreateDbContext()
        {
            return new StorageContext(new DbContextOptionsBuilder<StorageContext>().UseSqlite($"Data Source={_path};Pooling=False").Options);
        }
    }
}
