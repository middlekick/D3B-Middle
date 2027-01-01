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
using D3B.Bot.Ledgers;
using D3B.Bot.Prices;
using D3B.Data.Tests;
using D3B.Storage;
using D3B.Storage.Ledgers;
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
    private readonly List<KeptOperation> _operations = [];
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

    private static RunRecord Run(DateTimeOffset from, double hours, long kamas, long ashes = 0, long character = 1, int? server = Here, Dictionary<int, long>? prices = null, List<RunMark>? marks = null, int won = 1, string title = "Cloaque", string activity = "Fights")
    {
        return new RunRecord
        {
            AccountId = 1,
            CharacterId = character,
            CharacterName = $"Character {character}",
            Title = title,
            Activity = activity,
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

    private static RunRecord Timed(RunRecord run, string settings, long fight, long travel)
    {
        return new RunRecord
        {
            AccountId = run.AccountId,
            CharacterId = run.CharacterId,
            CharacterName = run.CharacterName,
            Title = run.Title,
            Activity = run.Activity,
            ServerId = run.ServerId,
            StartedAt = run.StartedAt,
            LastAt = run.LastAt,
            EndedAt = run.EndedAt,
            Outcome = run.Outcome,
            Kamas = run.Kamas,
            FightsWon = run.FightsWon,
            Items = run.Items,
            Settings = settings,
            Times = new() { [(int)RunPhase.Fight] = fight, [(int)RunPhase.Travel] = travel },
        };
    }

    // In French, its spaces plain; the page read of all that was kept.
    private async Task<StatisticsViewModel> PageAsync(params RunRecord[] runs)
    {
        var services = new ServiceCollection();

        if (!_isAutumn && _time.GetUtcNow() < Paris(12, 30, 20))
            _time.SetUtcNow(Paris(12, 30, 20).ToUniversalTime());

        services.AddDbContextFactory<StorageContext>(options => options.UseSqlite($"Data Source={_directory.Combine("d3b.db")};Pooling=False"));
        services.AddSingleton<RunBook>();
        services.AddSingleton<OperationBook>();
        services.AddSingleton(_prices);
        services.AddSingleton<TimeProvider>(_time);

        var provider = services.BuildServiceProvider();

        await using (var context = await provider.GetRequiredService<IDbContextFactory<StorageContext>>().CreateDbContextAsync(TestContext.Current.CancellationToken))
        {
            await context.Database.EnsureCreatedAsync(TestContext.Current.CancellationToken);
            context.Runs.AddRange(runs);
            context.Operations.AddRange(_operations);
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await provider.GetRequiredService<RunBook>().LoadAsync(TestContext.Current.CancellationToken);
        await provider.GetRequiredService<OperationBook>().LoadAsync(TestContext.Current.CancellationToken);

        var page = new StatisticsViewModel(new Localizer(Localizer.French));

        page.Refresh(provider);

        return page;
    }

    private void Moved(DateTimeOffset at, KamasNature nature, long amount, long purse, int? run = null, int? item = null, long quantity = 0, long character = 1)
    {
        _operations.Add(new KeptOperation { Key = $"{_operations.Count}", At = at, AccountId = 1, CharacterId = character, ServerId = Here, Nature = nature, Amount = amount, Purse = purse, RunId = run, ItemId = item, Quantity = quantity });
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
                "1 000 000 | 2 000 000 en tout, coûts déduits · 250 000 par personnage",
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

        Assert.Equal(["10 000 | donnés par les combats", "1 000 | 1 objet sans prix", "2 000 | 2 000 en tout, coûts déduits", "10 h 00 | 2 sessions"], Tiles(page).Take(4));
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
    public async Task TheResultCountsWhatCameInAndWentOutAndTheProfitWhatPlayingBrought()
    {
        // A purse opened at 1 000 000, and an hour of fights in it.
        Moved(Paris(12, 30, 9), KamasNature.Opening, 1_000_000, 1_000_000);
        Moved(Paris(12, 30, 10), KamasNature.Fight, 50_000, 1_050_000, quantity: 12);
        Moved(Paris(12, 30, 10), KamasNature.Reward, 5_000, 1_055_000);
        Moved(Paris(12, 30, 10), KamasNature.Travel, -1_000, 1_054_000);
        Moved(Paris(12, 30, 12), KamasNature.Sale, 200_000, 1_254_000, item: Ash, quantity: 100);
        Moved(Paris(12, 30, 12), KamasNature.Purchase, -30_000, 1_224_000, item: Ash, quantity: 10);
        Moved(Paris(12, 30, 12), KamasNature.Storage, -500_000, 724_000);
        Moved(Paris(12, 30, 13), KamasNature.Unexplained, -4_000, 720_000);

        var run = Run(Paris(12, 30, 10), 1, 50_000, 100);

        (run.Received, run.Costs) = (5_000, 1_000);

        var page = await PageAsync(run);

        // The sale is no gain of the hour, the bank no expense, and what nothing explains is told apart.
        Assert.Equal("+224 000 | 255 000 encaissés · 31 000 dépensés", Tiles(page)[0]);
        Assert.Equal("64 000 | 64 000 en tout, coûts déduits", Tiles(page)[2]);
        Assert.Equal(["+224 000", "255 000", "31 000", "-4 000"], page.Ledger.Tiles.Select(tile => Plain(tile.Value)));
        Assert.Equal(("1 000 000 → 720 000", "écart -4 000"), Assert.Single(page.Ledger.Purses.Select(purse => (Plain(purse.Detail), Plain(purse.Amount)))));
        Assert.Contains(page.Ledger.Natures, row => row.Name == "Banque ou coffre" && Plain(row.Detail) == "1 opération · hors du résultat" && !row.IsLoss);
        Assert.Contains(page.Ledger.Natures, row => row.Name == "Combats" && Plain(row.Detail) == "12 combats" && row.IsGain);
        Assert.Equal(7, page.Ledger.Operations.Count);
    }

    [Fact]
    public async Task APeriodEndsWithItsLastDayAndAFilterKeepsItsRunsAlone()
    {
        var yesterday = Run(Paris(12, 29, 22), 4, 4_000);
        var dungeon = Run(Paris(12, 30, 10), 1, 1_000, 10, character: 2, server: There, title: "Bouftou", activity: "Dungeon");

        Moved(Paris(12, 30, 11), KamasNature.Sale, 700, 700);

        var page = await PageAsync(yesterday, dungeon);

        page.ShowYesterdayCommand.Execute(null);

        // Two of its four hours, up to midnight; the sale is of the day after.
        Assert.Equal(("2 h 00", true, "Hier"), (page.TimeValue, page.Ledger.IsEmpty, page.FiltersText));

        (page.FirstDay, page.LastDay) = (new DateTime(2026, 12, 29), new DateTime(2026, 12, 30));
        Assert.True(page.IsChosen);
        Assert.Equal((2, 2), (page.Runs.Count, page.Days.Count));

        var activity = page.Filters.Single(filter => filter.NameKey == "FilterActivity");

        Assert.Equal(["Tous", "Donjon", "Fights"], activity.Options.Select(option => option.Name));
        activity.Selected = activity.Options[1];
        Assert.Equal("Bouftou", Assert.Single(page.Profiles).Name);
        Assert.Equal("Jours choisis · 1 filtre", page.FiltersText);

        // A sale is of no session: a filter of sessions leaves it out.
        Assert.True(page.Ledger.IsEmpty);

        page.ClearFiltersCommand.Execute(null);
        Assert.Equal((false, 2), (page.IsFiltered, page.Runs.Count));
    }

    [Fact]
    public async Task TwoSessionsStandSideBySideWithTheSettingsTheyDidNotShare()
    {
        var left = Timed(Run(Paris(12, 30, 9), 2, 190_000, ashes: 100, won: 20), """{"MostMonsters":4,"UseZaaps":true}""", fight: 1_200, travel: 400);
        var right = Timed(Run(Paris(12, 30, 14), 0.25, 40_000, ashes: 100, won: 5), """{"MostMonsters":6,"UseZaaps":true}""", fight: 900, travel: 0);
        var page = await PageAsync(left, right, Run(Paris(12, 30, 18), 1, 10));

        // The phases of all three: the last counted none.
        Assert.Equal(["combat 84 % 35 min", "trajet 16 % 6 min"], page.Phases.Select(phase => Plain($"{phase.Name} {phase.Rate} {phase.Detail}")));

        Click(page, 0);
        Assert.Equal((true, null), (page.IsComparing, page.Comparison));
        Click(page, 1);

        var comparison = page.Comparison!;

        Assert.Equal("Cloaque · 30/12/2026 09:00", Plain(comparison.Left));
        Assert.Contains("Par heure | 100 000 | 200 000", comparison.Rows.Select(row => Plain($"{row.Name} | {row.Left} | {row.Right}")).Select(row => row.Replace("Bénéfice estimé par heure", "Par heure", StringComparison.Ordinal)));
        Assert.Contains(comparison.Rows, row => Plain(row.Left) == "combat 75 % · trajet 25 %" && Plain(row.Right) == "combat 100 %");
        Assert.Equal(("MostMonsters", "4", "6"), (comparison.Settings.Single().Name, comparison.Settings.Single().Left, comparison.Settings.Single().Right));
        Assert.Equal("Moins d’une demi-heure : trop court pour conclure.", comparison.Warning);

        // A third takes the place of the first, and a session of before kept no settings.
        Click(page, 2);
        Assert.Equal([false, true, true], page.Runs.OrderBy(run => run.Pick!.RunId).Select(run => run.Pick!.IsOn));
        Assert.StartsWith("L’une des deux n’a pas gardé ses réglages", page.Comparison!.SettingsNote, StringComparison.Ordinal);
        page.StopComparingCommand.Execute(null);
        Assert.Null(page.Comparison);
        Assert.DoesNotContain(page.Runs, run => run.Pick!.IsOn);

        static void Click(StatisticsViewModel page, int index)
        {
            page.Runs.OrderBy(run => run.Pick!.RunId).ElementAt(index).Pick!.ToggleCommand.Execute(null);
        }
    }

    [Fact]
    public async Task TheChartsSetAPeriodBesideAsManyDaysBefore()
    {
        Moved(Paris(12, 30, 10), KamasNature.Fight, 600, 1_000);
        Moved(Paris(12, 30, 11), KamasNature.Purchase, -100, 900);
        Moved(Paris(12, 29, 10), KamasNature.Fight, 400, 400);
        Moved(Paris(12, 20, 10), KamasNature.Fight, 500, 500);

        var page = await PageAsync(Run(Paris(12, 29, 23), 2, 1_000, ashes: 100));

        page.ShowWeekCommand.Execute(null);
        page.ShowGrowthCommand.Execute(null);

        var rows = page.Growth.Rows.ToDictionary(row => row.Kind, row => Plain($"{row.Now} | {row.Before} | {row.Change}"));

        Assert.Equal("1 000 | 500 | +100%", rows[GrowthKind.Received]);
        Assert.Equal("100 | – | ", rows[GrowthKind.Spent]);

        // Nothing was ever counted of what is owned: unknown, not nothing.
        Assert.Equal("– | – | ", rows[GrowthKind.Wealth]);
        // The days before the first word was kept are not drawn as nothing earned.
        Assert.Equal((7, 4), (page.Growth.Points.Count, page.Growth.Before.Count));
        Assert.Equal((1, 1), (page.Growth.Points[^1].X, page.Growth.Points[^1].Y));
        Assert.Equal("600", page.Growth.Most);

        // The session over midnight gives each day its half.
        page.Growth.Rows.Single(row => row.Kind is GrowthKind.Loot).ChooseCommand.Execute(null);
        Assert.Equal([1, 1], page.Growth.Points.TakeLast(2).Select(point => point.Y));
        Assert.True(page is { IsSessions: false, IsLedger: false, ShowsSessions: false });
        page.ShowLedgerCommand.Execute(null);
        Assert.True(page is { IsGrowth: false, IsLedger: true });
    }

    [Fact]
    public async Task TheExportHoldsWhatThePageCountsAndRunsNoFormula()
    {
        var run = Run(Paris(12, 30, 10), 1, 1_000, 10, title: "=1+1;\"x\"");

        Moved(Paris(12, 30, 11), KamasNature.Purchase, -700, 300, item: Ash, quantity: 10);

        var page = await PageAsync(run);
        var (name, content) = page.Export();
        var lines = Encoding.UTF8.GetString(content).Split("\r\n");

        Assert.Equal("d3b-sessions-20261230-2000.csv", name);
        Assert.Equal(Encoding.UTF8.GetPreamble(), content[..3]);
        Assert.Equal($"1;2026-12-30 10:00:00;2026-12-30 11:00:00;60;Character 1;{Here};\"'=1+1;\"\"x\"\"\";Fights;;1;0;0;0;1000;0;1000;2000;0;vu", lines[1]);
        Assert.Equal(lines[0].Split(';').Length, page.Localizer["StatisticsCsvHeaders"].Split('|').Length);

        page.ShowLedgerCommand.Execute(null);
        lines = Encoding.UTF8.GetString(page.Export().Content).Split("\r\n");

        Assert.Equal($"2026-12-30 11:00:00;Character 1;{Here};Achats;Ressource {Ash};10;-700;300;vu;", lines[1]);
    }

    [Fact]
    public async Task ThePageHoldsAtEachSizeAndInEachLanguage()
    {
        var from = Paris(12, 30, 14);
        var known = Run(Paris(12, 29, 22), 4, 12_345_678, 2_000_000);

        known.Items[Unpriced] = 3;

        foreach (var (nature, index) in Enum.GetValues<KamasNature>().Select((nature, index) => (nature, index)))
            Moved(from.AddMinutes(index), nature, (index % 2 is 0 ? 1 : -1) * 123_456_789L, 987_654_321, item: nature is KamasNature.Sale or KamasNature.Purchase ? Ash : null, quantity: 1_000, character: 1 + (index % 4));

        var page = await PageAsync([known, Timed(Run(from, 5, 9_000, character: 5, server: null, won: 90), """{"MostMonsters":4}""", 9_000, 4_000), .. Enumerable.Range(1, 4).Select(character => Run(from, 2, 11_300_000, 123_000, character, prices: new() { [Ash] = 80 }))]);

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
                    page.ShowLedgerCommand.Execute(null);
                    cut.AddRange(Layouts.Cut(window, view, $"ledger-{culture.TwoLetterISOLanguageName}"));
                    page.ShowGrowthCommand.Execute(null);
                    cut.AddRange(Layouts.Cut(window, view, $"growth-{culture.TwoLetterISOLanguageName}"));
                    page.ShowSessionsCommand.Execute(null);

                    if (page.Comparison is null)
                    {
                        page.Runs[0].Pick!.ToggleCommand.Execute(null);
                        page.Runs[1].Pick!.ToggleCommand.Execute(null);
                    }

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
