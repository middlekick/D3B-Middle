using System.Collections.Frozen;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D3B.App.Localization;
using D3B.App.ViewModels;
using D3B.App.ViewModels.Prices;
using D3B.App.Views;
using D3B.Bot.Activities;
using D3B.Bot.Fighting;
using D3B.Bot.Prices;
using D3B.Bot.Tests.Runtime;
using D3B.Data.Items;
using D3B.Data.Tests;
using D3B.Protocol.Game;
using D3B.Storage;
using D3B.Storage.Runs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.App.Tests.Views;

/// <summary>The prices' tab and the balance of the sessions, as the window draws them (D655, D656).</summary>
public sealed class PricesViewTests : IAsyncDisposable
{
    private readonly TemporaryDirectory _directory = new();
    private readonly TestGameData _game = new();
    private readonly TestPlay _play = TestPlay.WithAnOpenSubArea();

    public async ValueTask DisposeAsync()
    {
        await _play.DisposeAsync();
        _directory.Dispose();
    }

    private static string Plain(string text)
    {
        return text.Replace('\u202F', ' ').Replace('\u00A0', ' ');
    }

    private static Characteristic Value(int id, int value)
    {
        return new Characteristic { Id = id, Value = new CharacteristicValue { Total = value } };
    }

    private static List<string> TextsOf<TView>(Window window)
        where TView : Control
    {
        Dispatcher.UIThread.RunJobs();

        return [.. window.GetVisualDescendants().OfType<TView>().Single(view => view.IsEffectivelyVisible).GetVisualDescendants().OfType<TextBlock>().Where(block => block.IsEffectivelyVisible).Select(block => block.Text).OfType<string>().Where(text => text.Length > 0)];
    }

    // The amulet: an equipment of level 1, made of three ashes at 120 kamas, sold for 1,000 (D685).
    private static void FilterTheItems(PricesViewModel prices)
    {
        Assert.Equal(3, prices.Items.Count);
        Assert.Equal(["9 000 kamas", "1 000 kamas", "120 kamas"], prices.Items.Select(item => Plain(item.Price)));

        prices.ShowCategoryCommand.Execute((int)ItemCategory.Equipment);

        var amulet = Assert.Single(prices.Items);

        Assert.Contains("360", amulet.Craft, StringComparison.Ordinal);
        Assert.Contains("+640", amulet.Craft, StringComparison.Ordinal);
        Assert.True(amulet.IsGain);
        Assert.Equal(2, prices.Types.Count);
        prices.ShowCategoryCommand.Execute(PriceChoiceViewModel.Everything);

        prices.Sort = prices.Sorts.Single(sort => sort.Id == (int)PriceSort.Rise);
        Assert.Equal("+89900%", Plain(prices.Items[0].Change));
        prices.Source = prices.Sources.Single(source => source.Id == (int)ItemSource.Gathered);
        Assert.Equal("120 kamas", Plain(Assert.Single(prices.Items).Price));
        prices.Source = prices.Sources[0];
        prices.Sort = prices.Sorts.Single(sort => sort.Id == (int)PriceSort.Gain);
        Assert.Equal(amulet.Name, Assert.Single(prices.Items).Name);
        prices.Sort = prices.Sorts[0];
        prices.LeastLevel = 150;
        Assert.Empty(prices.Items);
        prices.LeastLevel = 1;
    }

    [Fact]
    public async Task TheItemsShowTheirPriceAndWhereTheyComeFromAndTheZonesTheirKamasAnHourEstimatedThenMeasured()
    {
        using var host = await TestHosts.WithQuestsAsync(_play, _directory.Combine("d3b.db"), _play.Tables, _play.World, _game.Texts);
        var cancellation = TestContext.Current.CancellationToken;
        var prices = host.Services.GetRequiredService<PriceBook>();
        var book = host.Services.GetRequiredService<RunBook>();
        var now = _play.Time.GetUtcNow();
        var today = DateOnly.FromDateTime(now.UtcDateTime);

        prices.Learn(today.AddDays(-1), new Dictionary<int, long> { [TestPlay.Ash] = 100, [TestPlay.Bread] = 10 }.ToFrozenDictionary());
        prices.Learn(today, new Dictionary<int, long> { [TestPlay.Ash] = 120, [TestPlay.Bread] = 9_000, [TestPlay.Amulet] = 1_000 }.ToFrozenDictionary());

        var (connection, bot) = await _play.EnterAsync(301, TestPlay.MapId);

        connection.Server(new SpellsEvent { Spells = { new SpellItem { SpellId = TestPlay.BlowSpellId, Grade = 1 } } });
        connection.Server(new CharacterStatsEvent { Stats = new CharacterStats { Characteristics = { Value(0, 500), Value(1, 6), Value(23, 3) } } });
        await bot.ProcessedAsync();

        var runner = await TestHosts.RunningAsync(host);
        var localizer = Localizer.Instance;

        var (items, estimated, measured, balance, activity) = await HeadlessUnitTestSession.GetOrStartForAssembly(typeof(PricesViewTests).Assembly).Dispatch(async () =>
        {
            localizer.Use(Localizer.French);

            var main = new MainViewModel(runner, localizer);
            var window = new MainWindow { DataContext = main, Width = 1440, Height = 900 };

            main.Refresh();
            window.Show();
            main.ShowPrices();

            var farmed = TextsOf<PricesView>(window);

            Drawings.Draw(window, "prices-items-fr");
            FilterTheItems(main.Prices);

            // The ash read in the auction house: the lot of ten, dearer than the average, is what it is worth (D694).
            Assert.All(main.Prices.Items, item => Assert.False(item.IsRead));
            prices.NoteMarket(TestPlay.Ash, new MarketPrice(now, [0, 2_000, 0, 0]));
            prices.SettleMarket();
            main.Refresh();

            var read = Assert.Single(main.Prices.Items, item => item.IsRead);

            Assert.Equal(("200 kamas", "+20%", "lu en HDV"), (Plain(read.Price), read.Change, read.Origin));
            Assert.Contains("Par 10 : 2 000 kamas", Plain(read.OriginTip), StringComparison.Ordinal);
            Assert.EndsWith("1 lu en HDV", main.Prices.Summary, StringComparison.Ordinal);
            prices.RememberMarket(new Dictionary<int, MarketPrice> { [TestPlay.Ash] = new(now.AddDays(-PriceBook.MarketDays - 1), [0, 2_000, 0, 0]) });
            main.Refresh();
            Assert.All(main.Prices.Items, item => Assert.False(item.IsRead));

            // Another server's prices show once chosen, and those kept without one stay apart (D758).
            prices.Learn(today.AddDays(-3), new Dictionary<int, long> { [TestPlay.Bread] = 77 }.ToFrozenDictionary(), 401);
            main.Prices.Server = null;
            main.Refresh();
            Assert.Equal(["0", "401"], main.Prices.Servers.Select(server => server.Key));
            main.Prices.Server = main.Prices.Servers.Single(server => server.Key is "401");
            Assert.Equal("77 kamas", Plain(Assert.Single(main.Prices.Items).Price));
            Assert.NotNull(main.Prices.Items[0].History);
            main.Prices.ShowDungeonTriesCommand.Execute(null);
            Assert.True(main.Prices is { ShowsItems: false, ShowsSales: false, ShowsServers: true, IsBrowsing: false });
            Assert.Contains("Parcours simple", TextsOf<DungeonsView>(window));
            main.Prices.ShowSalesCommand.Execute(null);
            Assert.True(main.Prices is { ShowsItems: false, ShowsServers: true, IsBrowsing: false });
            Assert.Contains("Vendus", TextsOf<SalesView>(window));
            main.Prices.Server = main.Prices.Servers.Single(server => server.Key is "0");

            // The sessions below hold no server: they are worth what the last one entered says.
            prices.Learn(today, prices.Of(today)!);
            main.Prices.MostLevel = 200;
            main.Prices.ShowTabCommand.Execute(true);
            await main.Prices.Reckoning.WaitAsync(TimeSpan.FromSeconds(20), cancellation);

            var reckoned = TextsOf<PricesView>(window);

            Drawings.Draw(window, "prices-estimated-fr");

            // Two sessions of two hours played there: what was brought replaces what was reckoned.
            await using (var context = await host.Services.GetRequiredService<IDbContextFactory<StorageContext>>().CreateDbContextAsync(cancellation))
            {
                context.Runs.Add(new RunRecord { AccountId = TestPlay.AccountId, CharacterId = TestPlay.CharacterId, CharacterName = "Character", Title = "Larves", Activity = "Fights", SubAreaId = TestPlay.SubAreaId, StartedAt = now.AddHours(-9), LastAt = now.AddHours(-7), EndedAt = now.AddHours(-7), Outcome = ActivityOutcome.Stopped, Items = new() { [TestPlay.Ash] = 100 }, Kamas = 6_000, FightsWon = 90 });
                context.Runs.Add(new RunRecord { AccountId = TestPlay.AccountId, CharacterId = TestPlay.CharacterId, CharacterName = "Character", Title = "Larves", Activity = "Fights", SubAreaId = TestPlay.SubAreaId, StartedAt = now.AddHours(-3), LastAt = now.AddHours(-1), EndedAt = now.AddHours(-1), Outcome = ActivityOutcome.Stopped, Items = new() { [TestPlay.Ash] = 100 }, Kamas = 24_000, FightsWon = 110 });

                // A session whose loot was lost, as before D697: nine hours of fights said to bring their kamas alone count for nothing.
                context.Runs.Add(new RunRecord { AccountId = TestPlay.AccountId, CharacterId = TestPlay.CharacterId, CharacterName = "Character", Title = "Larves", Activity = "Fights", SubAreaId = TestPlay.SubAreaId, StartedAt = now.AddHours(-30), LastAt = now.AddHours(-21), EndedAt = now.AddHours(-21), Outcome = ActivityOutcome.Stopped, Kamas = 900, FightsWon = 400 });
                await context.SaveChangesAsync(cancellation);
            }

            await book.LoadAsync(cancellation);
            main.Refresh();

            var played = TextsOf<PricesView>(window);

            // Ten minutes that brought a fortune elsewhere never come first unless they say how little that is (D780).
            Assert.Contains("14 000 kamas/h. 4 h jouées en 2 sessions, 200 combats gagnés, confiance correcte.", Plain(main.Prices.Advice!), StringComparison.Ordinal);
            Assert.DoesNotContain("Trop peu joué", main.Prices.Advice, StringComparison.Ordinal);
            main.Prices.First = main.Prices.Priorities.Single(choice => choice.Id == (int)ZonePriority.Resource);
            Assert.Equal("Écris la ressource que tu veux dans la recherche.", main.Prices.Advice);
            main.Prices.Query = main.Prices.Items.Single(item => item.Where.Length > 0 && item.IsRead is false && Plain(item.Price) == "120 kamas").Name;
            Assert.EndsWith("à l’heure", Assert.Single(main.Prices.Zones).Given, StringComparison.Ordinal);
            main.Prices.Second = main.Prices.Others.Single(choice => choice.Id == (int)ZonePriority.Experience);
            main.Prices.First = main.Prices.Priorities[0];
            main.Prices.Second = main.Prices.Others[0];
            main.Prices.Query = "";
            main.Prices.Zones[0].OpenCommand.Execute(null);

            var opened = TextsOf<PricesView>(window);

            var cut = new List<string>();

            foreach (var culture in new[] { Localizer.English, Localizer.Spanish, Localizer.French })
            {
                localizer.Use(culture);
                main.Refresh();
                main.Prices.Zones[0].IsOpen = true;
                cut.AddRange(Layouts.Cut(window, window, $"zones-{culture.TwoLetterISOLanguageName}"));
            }

            Assert.Empty(cut);
            (window.Width, window.Height) = (1440, 900);
            Assert.Contains("Victoires", opened);
            Assert.Contains("compté à partir de ta prochaine session", opened);

            Drawings.Draw(window, "prices-zones-fr");
            main.Prices.ShowPlacesCommand.Execute("Dungeons");
            Assert.Empty(main.Prices.Zones);
            main.Prices.ShowPlacesCommand.Execute("All");
            main.Prices.OnlyMeasured = true;
            main.Prices.Query = "zzz";
            Assert.Empty(main.Prices.Zones);
            main.Prices.Query = "";
            Assert.Single(main.Prices.Zones).MakeCommand.Execute(null);

            var profile = Assert.IsType<ProfileViewModel>(main.Editor.Items.Single(tab => tab.Content is ProfileViewModel).Content);

            main.ShowStatistics();
            main.Statistics.ShowAllCommand.Execute(null);
            main.Refresh();

            var statistics = TextsOf<StatisticsView>(window);

            Drawings.Draw(window, "prices-balance-fr");
            localizer.Use(Localizer.English);
            window.Close();

            return (farmed, reckoned, played, statistics, profile.EditActivity?.Definition?.Id);
        }, cancellation);

        Assert.Contains("120 kamas", items);
        Assert.Contains("+20%", items);
        Assert.Contains("estimé", estimated);
        Assert.DoesNotContain("mesuré", estimated);

        // (12,000 + 6,000 + 12,000 + 24,000) in four hours, rounded to the thousand.
        Assert.Contains("mesuré", measured);
        Assert.Contains(measured, text => Plain(text) == "14 000 kamas/h");
        Assert.Contains(measured, text => Plain(text) == "Par heure : 8 000 kamas reçus, 6 000 en objets");
        Assert.Contains(balance, text => Plain(text) == "30 900");
        Assert.Contains(balance, text => Plain(text) == "24 000");
        // The nine hours whose loot was lost count for no rate: 54,000 in the four others.
        Assert.Contains(balance, text => Plain(text) == "13 500");
        Assert.Contains(balance, text => Plain(text) == "36 000 kamas · 18 000 kamas/h");
        Assert.Contains("+100% par heure depuis la dernière fois", balance);
        Assert.All(items.Concat(estimated).Concat(measured).Concat(balance), text => Assert.False(text.StartsWith('[') || text.Contains("Avalonia.Data", StringComparison.Ordinal), text));
        Assert.Equal(FightingModule.ActivityId, activity);
    }
}
