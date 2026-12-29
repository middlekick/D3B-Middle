using System.Collections.Frozen;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D3B.App.Localization;
using D3B.App.ViewModels;
using D3B.App.Views;
using D3B.Bot.Activities;
using D3B.Bot.Fighting;
using D3B.Bot.Prices;
using D3B.Bot.Tests.Runtime;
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
        prices.Learn(today, new Dictionary<int, long> { [TestPlay.Ash] = 120, [TestPlay.Bread] = 9_000 }.ToFrozenDictionary());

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
            main.Prices.OnlyFarmed = false;
            Assert.Equal(2, main.Prices.Items.Count);
            main.Prices.RisingFirst = true;
            main.Prices.ShowTabCommand.Execute(true);
            await main.Prices.Reckoning.WaitAsync(TimeSpan.FromSeconds(20), cancellation);

            var reckoned = TextsOf<PricesView>(window);

            Drawings.Draw(window, "prices-estimated-fr");

            // Two sessions of two hours played there: what was brought replaces what was reckoned.
            await using (var context = await host.Services.GetRequiredService<IDbContextFactory<StorageContext>>().CreateDbContextAsync(cancellation))
            {
                context.Runs.Add(new RunRecord { AccountId = TestPlay.AccountId, CharacterId = TestPlay.CharacterId, CharacterName = "Character", Title = "Larves", Activity = "Fights", SubAreaId = TestPlay.SubAreaId, StartedAt = now.AddHours(-9), LastAt = now.AddHours(-7), EndedAt = now.AddHours(-7), Outcome = ActivityOutcome.Stopped, Items = new() { [TestPlay.Ash] = 100 }, Kamas = 6_000, FightsWon = 90 });
                context.Runs.Add(new RunRecord { AccountId = TestPlay.AccountId, CharacterId = TestPlay.CharacterId, CharacterName = "Character", Title = "Larves", Activity = "Fights", SubAreaId = TestPlay.SubAreaId, StartedAt = now.AddHours(-3), LastAt = now.AddHours(-1), EndedAt = now.AddHours(-1), Outcome = ActivityOutcome.Stopped, Items = new() { [TestPlay.Ash] = 100 }, Kamas = 24_000, FightsWon = 110 });
                await context.SaveChangesAsync(cancellation);
            }

            await book.LoadAsync(cancellation);
            main.Refresh();

            var played = TextsOf<PricesView>(window);

            Drawings.Draw(window, "prices-zones-fr");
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

        // The bread is neither dropped nor gathered: shown once asked for.
        Assert.DoesNotContain(items, text => text.Contains("000 kamas", StringComparison.Ordinal));
        Assert.Contains("120 kamas", items);
        Assert.Contains("+20%", items);
        Assert.Contains("estimé", estimated);
        Assert.DoesNotContain("mesuré", estimated);

        // (12,000 + 6,000 + 12,000 + 24,000) in four hours, rounded to the thousand.
        Assert.Contains("mesuré", measured);
        Assert.Contains(measured, text => Plain(text) == "14 000 kamas/h");
        Assert.Contains(balance, text => Plain(text) == "54 000 kamas · 13 500 kamas/h");
        Assert.Contains(balance, text => Plain(text) == "36 000 kamas · 18 000 kamas/h");
        Assert.Contains("+100% par heure depuis la dernière fois", balance);
        Assert.All(items.Concat(estimated).Concat(measured).Concat(balance), text => Assert.False(text.StartsWith('[') || text.Contains("Avalonia.Data", StringComparison.Ordinal), text));
        Assert.Equal(FightingModule.ActivityId, activity);
    }
}
