using System.Collections.Frozen;
using System.Text;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D3B.App.Localization;
using D3B.App.Tests.Views;
using D3B.App.ViewModels.Statistics;
using D3B.App.Views;
using D3B.Bot.Activities;
using D3B.Bot.Prices;
using D3B.Data.Tests;
using D3B.Storage;
using D3B.Storage.Runs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace D3B.App.Tests.ViewModels.Statistics;

public sealed class StatisticsViewModelTests : IDisposable
{
    private const int Ash = 303;
    private const int Unpriced = 999;
    private const int Here = 291;
    private const int There = 293;

    private static readonly DateOnly _day = new(2026, 12, 30);

    private readonly TemporaryDirectory _directory = new();
    private readonly PriceBook _prices = new();
    private bool _isAutumn;
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 10, 26, 9, 0, 0, TimeSpan.Zero));

    public StatisticsViewModelTests()
    {
        _time.SetLocalTimeZone(TimeZoneInfo.FindSystemTimeZoneById("Romance Standard Time"));
        _prices.Learn(_day, new Dictionary<int, long> { [Ash] = 100 }.ToFrozenDictionary(), Here);
    }

    public void Dispose()
    {
        _directory.Dispose();
    }

    private static DateTimeOffset Paris(int month, int day, int hour, int minute = 0, int offset = 1)
    {
        return new DateTimeOffset(2026, month, day, hour, minute, 0, TimeSpan.FromHours(offset));
    }

    private static RunRecord Run(DateTimeOffset from, double hours, long kamas, long ashes = 0, long character = 1, int? server = Here, Dictionary<int, long>? prices = null, List<RunMark>? marks = null, int won = 1)
    {
        return new RunRecord
        {
            AccountId = 1,
            CharacterId = character,
            CharacterName = $"Character {character}",
            Title = "Cloaque",
            Activity = "Fights",
            ServerId = server,
            StartedAt = from,
            LastAt = from.AddHours(hours),
            EndedAt = from.AddHours(hours),
            Outcome = ActivityOutcome.Stopped,
            Kamas = kamas,
            FightsWon = won,
            Items = ashes > 0 ? new() { [Ash] = ashes } : [],
            Prices = prices,
            Marks = marks ?? [],
        };
    }

    // In French, its spaces plain; the page read of all that was kept.
    private async Task<StatisticsViewModel> PageAsync(params RunRecord[] runs)
    {
        var services = new ServiceCollection();

        if (!_isAutumn && _time.GetUtcNow() < Paris(12, 30, 20))
            _time.SetUtcNow(Paris(12, 30, 20));

        services.AddDbContextFactory<StorageContext>(options => options.UseSqlite($"Data Source={_directory.Combine("d3b.db")};Pooling=False"));
        services.AddSingleton<RunBook>();
        services.AddSingleton(_prices);
        services.AddSingleton<TimeProvider>(_time);

        var provider = services.BuildServiceProvider();

        await using (var context = await provider.GetRequiredService<IDbContextFactory<StorageContext>>().CreateDbContextAsync(TestContext.Current.CancellationToken))
        {
            await context.Database.EnsureCreatedAsync(TestContext.Current.CancellationToken);
            context.Runs.AddRange(runs);
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await provider.GetRequiredService<RunBook>().LoadAsync(TestContext.Current.CancellationToken);

        var page = new StatisticsViewModel(new Localizer(Localizer.French));

        page.Refresh(provider);

        return page;
    }

    private static string[] Tiles(StatisticsViewModel page)
    {
        return [.. page.Tiles.Select(tile => Plain($"{tile.Value} | {tile.Detail}"))];
    }

    private static string Plain(string text)
    {
        var plain = new StringBuilder(text);

        return plain.Replace('\u202F', ' ').Replace('\u00A0', ' ').ToString();
    }

    [Fact]
    public async Task FourCharactersPlayingTogetherPlayTheSameTwoHours()
    {
        var from = Paris(12, 30, 14);
        var page = await PageAsync([.. Enumerable.Range(1, 4).Select(character => Run(from, 2, 300_000, 2_000, character))]);

        Assert.Equal(
            [
                "1 200 000 | donnés par les combats",
                "800 000 | pas encore vendu",
                "1 000 000 | 250 000 par personnage",
                "2 h 00 | 8 h 00 cumulées · 4 sessions",
                "4 | 100 % de victoires · 0 perdus · 0 morts",
            ],
            Tiles(page));
    }

    [Fact]
    public async Task ASessionOverMidnightIsSharedByWhatWasNotedThenElseByItsTimeWhichIsSaid()
    {
        _time.SetUtcNow(Paris(12, 31, 9));

        var midnight = Paris(12, 31, 0);
        var noted = Run(Paris(12, 30, 23), 2, 1_000, 40, marks: [new RunMark(midnight.AddSeconds(3), 900, 0, 1, 0, 0, new() { [Ash] = 30 })]);
        var page = await PageAsync(noted);

        // Of 1,000 kamas and 40 ashes, 900 and 30 came before midnight.
        Assert.Equal(["100", "1 000"], Tiles(page).Take(2).Select(tile => tile.Split(" | ")[0]));
        Assert.Equal("1 h 00", page.TimeValue);
        Assert.DoesNotContain("estimé", page.Notes, StringComparison.Ordinal);

        page.ShowWeekCommand.Execute(null);

        Assert.Equal(["3 900 kamas · 1 h 00", "1 100 kamas · 1 h 00"], page.Days.TakeLast(2).Select(day => Plain(day.Tip.Split('\n')[1])));
        Assert.Equal("2 h 00", page.TimeValue);
    }

    [Fact]
    public async Task ASessionOverMidnightThatNotedNothingIsSharedByItsTime()
    {
        _time.SetUtcNow(Paris(12, 31, 9));

        var page = await PageAsync(Run(Paris(12, 30, 23), 4, 1_000, 40));

        Assert.Equal(["750", "3 000"], Tiles(page).Take(2).Select(tile => tile.Split(" | ")[0]));
        Assert.Contains("1 session coupée par la période, partagée selon le temps : estimé", page.Notes, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ADayOfTheWeekBeforeTheClocksChangeStillBeginsAtItsOwnMidnight()
    {
        // The clocks went back on 25 October: the 20th began at 22:00 of the 19th, universal time, and not at 23:00.
        _isAutumn = true;

        var page = await PageAsync(Run(Paris(10, 19, 23, 30, offset: 2), 1, 0), Run(Paris(10, 25, 0, offset: 2), 25, 0));

        page.ShowWeekCommand.Execute(null);

        // Half an hour of the 20th, and the twenty-five hours of the 25th, whole.
        Assert.Equal("25 h 30", page.TimeValue);
        Assert.EndsWith("· 25 h 00", Plain(page.Days[^2].Tip), StringComparison.Ordinal);
    }

    [Fact]
    public async Task EachSessionIsWorthWhatItsOwnServerSays()
    {
        // The last server entered shows; it says nothing of the other's sessions.
        _prices.Learn(_day, new Dictionary<int, long> { [Ash] = 7 }.ToFrozenDictionary(), There);

        var page = await PageAsync(Run(Paris(12, 30, 10), 1, 0, 10, character: 1), Run(Paris(12, 30, 12), 1, 0, 10, character: 2, server: There), Run(Paris(12, 30, 14), 1, 0, 10, character: 3, server: null));

        Assert.Equal(["70 kamas · 70 kamas/h", "70 kamas · 70 kamas/h", "1 000 kamas · 1 000 kamas/h"], page.Runs.Select(run => Plain(run.Worth)));
        Assert.Equal("valeur d'aujourd'hui, serveur inconnu", page.Runs[0].Note);
        Assert.Contains("1 ancienne session au serveur inconnu", page.Notes, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ASessionKeepsWhatItWasWorthAtItsEnd()
    {
        var page = await PageAsync(Run(Paris(12, 30, 14), 1, 0, 10, prices: new() { [Ash] = 80 }));

        Assert.Equal(("800 kamas · 800 kamas/h", "1 000 aux prix d'aujourd'hui", ""), (Plain(page.Runs[0].Worth), Plain(page.Runs[0].Now), page.Runs[0].Note));

        _prices.Learn(_day.AddDays(1), new Dictionary<int, long> { [Ash] = 500 }.ToFrozenDictionary(), Here);
        page.Refresh(null);

        Assert.Equal(("800 kamas · 800 kamas/h", "5 000 aux prix d'aujourd'hui"), (Plain(page.Runs[0].Worth), Plain(page.Runs[0].Now)));
        Assert.StartsWith("800 |", Tiles(page)[1], StringComparison.Ordinal);
    }

    [Fact]
    public async Task WhatIsNotKnownIsSaidAndLeftOutOfTheRates()
    {
        var known = Run(Paris(12, 30, 10), 1, 1_000, 10);

        known.Items[Unpriced] = 3;

        // Nine hours of fights whose loot went unrecorded.
        var page = await PageAsync(known, Run(Paris(12, 30, 11), 9, 9_000, won: 90));

        Assert.Equal(["10 000 | donnés par les combats", "1 000 | 1 objet sans prix", "2 000 | kamas encaissés et butin", "10 h 00 | 2 sessions"], Tiles(page).Take(4));
        Assert.Contains("1 session au butin inconnu, écartée des rendements", page.Notes, StringComparison.Ordinal);
        Assert.Equal("2 000 kamas/h", Plain(Assert.Single(page.Profiles).Rate));
        Assert.Equal("butin inconnu, écartée des rendements", page.Runs[0].Note);
        Assert.Equal(["1 000 kamas", "sans prix"], page.Resources.Select(resource => Plain(resource.Worth!)));
    }

    [Fact]
    public async Task AYearOfSessionsCountsWholeAndListsTheLast()
    {
        var page = await PageAsync([.. Enumerable.Range(0, 300).Select(back => Run(Paris(12, 30, 10).AddDays(-back), 1, 10, 1))]);

        page.ShowAllCommand.Execute(null);

        Assert.Equal(("300 h 00", 100, "100 dernières sur 300"), (page.TimeValue, page.Runs.Count, page.RunCount));
    }

    [Fact]
    public async Task ThePageHoldsAtEachSizeAndInEachLanguage()
    {
        var from = Paris(12, 30, 14);
        var known = Run(Paris(12, 29, 22), 4, 12_345_678, 2_000_000);

        known.Items[Unpriced] = 3;

        var page = await PageAsync([known, Run(from, 5, 9_000, character: 5, server: null, won: 90), .. Enumerable.Range(1, 4).Select(character => Run(from, 2, 11_300_000, 123_000, character, prices: new() { [Ash] = 80 }))]);

        page.ShowAllCommand.Execute(null);

        var cut = await HeadlessUnitTestSession.GetOrStartForAssembly(typeof(StatisticsViewModelTests).Assembly).Dispatch(
            () =>
            {
                var cut = new List<string>();
                var view = new StatisticsView { DataContext = page };

                // What the window's own columns leave the page.
                var window = new Window { Content = view };

                window.Show();

                foreach (var culture in new[] { Localizer.English, Localizer.French, Localizer.Spanish })
                {
                    page.Localizer.Use(culture);
                    Localizer.Instance.Use(culture);
                    page.Refresh(null);
                    cut.AddRange(Layouts.Cut(window, view, $"statistics-{culture.TwoLetterISOLanguageName}"));
                    window.Width = 960;
                    Dispatcher.UIThread.RunJobs();
                    cut.AddRange(view.GetVisualDescendants().OfType<TextBlock>().Where(text => text.DataContext is StatisticsTileViewModel && text.TextLayout.TextLines.Any(line => line.HasCollapsed)).Select(text => $"{culture}: {text.Text}"));
                }

                Localizer.Instance.Use(Localizer.English);
                window.Close();

                return cut;
            },
            TestContext.Current.CancellationToken);

        Assert.Empty(cut);
    }
}
