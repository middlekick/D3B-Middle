using System.Collections.Frozen;
using System.Collections.Immutable;
using Avalonia.Controls;
using Avalonia.Headless;
using D3B.App.Localization;
using D3B.App.Tests.Views;
using D3B.App.ViewModels.Prices;
using D3B.App.Views;
using D3B.Bot.Activities;
using D3B.Bot.Characters;
using D3B.Bot.Dungeons;
using D3B.Bot.Ledgers;
using D3B.Bot.Prices;
using D3B.Bot.Stocks;
using D3B.Bot.Tests.Runtime;
using D3B.Data.Tests;
using D3B.Storage;
using D3B.Storage.Ledgers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace D3B.App.Tests.ViewModels.Prices;

/// <summary>The dungeons as they were tried: each cause of a stop apart, and a net or what is missing to tell it (D774 to D776).</summary>
public sealed class DungeonsViewModelTests : IAsyncDisposable
{
    private const int Here = 291;
    private const int Stone = 9_686;
    private const int FullStone = 7_010;

    private static readonly DateTimeOffset _now = new(2027, 1, 1, 20, 0, 0, TimeSpan.Zero);

    private readonly TemporaryDirectory _directory = new();
    private readonly TestPlay _play = new();
    private readonly DungeonPasses _passes = new();
    private readonly PriceBook _prices = new();
    private readonly StockBook _stocks = new();
    private readonly OperationBook _operations;

    public DungeonsViewModelTests()
    {
        _operations = new OperationBook(new Contexts(_directory.Combine("dungeons.db")));
        _prices.Learn(new DateOnly(2027, 1, 1), new Dictionary<int, long> { [TestPlay.Ash] = 100, [TestPlay.DungeonKeyId] = 500, [Stone] = 200 }.ToFrozenDictionary(), Here);
    }

    public async ValueTask DisposeAsync()
    {
        await _play.DisposeAsync();
        _directory.Dispose();
    }

    private static string Plain(string text)
    {
        return text.Replace('\u202F', ' ').Replace('\u00A0', ' ');
    }

    private static ImmutableDictionary<int, long> Count(params (int Item, long Quantity)[] items)
    {
        return items.ToImmutableDictionary(pair => pair.Item, pair => pair.Quantity);
    }

    private static DungeonPass Pass(int dungeon, double hoursAgo, DungeonPassEnd end, int won, int rooms)
    {
        var start = _now.AddHours(-hoursAgo);

        return new DungeonPass(Guid.NewGuid(), new CharacterKey(1, 1), Here, dungeon, start) { LastAt = start.AddMinutes(20), End = end, IsWhole = true, Won = won, Rooms = rooms };
    }

    private static DungeonPass Captured(int dungeon, double hoursAgo)
    {
        return Pass(dungeon, hoursAgo, DungeonPassEnd.Done, 2, 2) with
        {
            Fights = 2,
            Kamas = 1_000,
            Items = Count((TestPlay.Ash, 10)),
            Spent = Count((TestPlay.DungeonKeyId, 1), (Stone, 1)),
            Souls = Count((TestPlay.MuldoId, 1)),
            SoulItems = [FullStone],
        };
    }

    private ServiceProvider Services()
    {
        return new ServiceCollection().AddSingleton(_passes).AddSingleton(_stocks).AddSingleton(_prices).AddSingleton(_operations).AddSingleton(_play.Tables)
            .AddSingleton<TimeProvider>(new FakeTimeProvider(_now)).BuildServiceProvider();
    }

    private DungeonsViewModel Page(Localizer? localizer = null)
    {
        var page = new DungeonsViewModel(localizer ?? new Localizer(Localizer.French));

        page.Refresh(Services(), Here);

        return page;
    }

    [Fact]
    public void TheNetIsUnknownUntilTheCapturesSaleIsSeenThenToldWithItsDelay()
    {
        _passes.Remember(Captured(TestPlay.DungeonId, 10));
        _passes.Remember(Captured(TestPlay.DungeonId, 8));

        var row = Assert.Single(Page().Rows);

        Assert.Equal((true, "Net inconnu"), (row.IsSimple, row.Net));
        Assert.Equal("2 essais · 2 réussis · 20 min en moyenne", row.Tries);
        Assert.Equal("butin 4 000 · clés 1 000 · pierres d'âme 400", Plain(row.Balance));
        Assert.Equal("2 captures · aucune pierre pleine vue vendue : prix et délai inconnus", row.Souls);

        // 4,000 less 1,400 over two tries, the filled stones left out.
        Assert.Equal("Il manque le prix de vente des captures. Sans elles : +1 300 par essai", Plain(row.Missing));

        _operations.Show([new KeptOperation { Id = 1, Key = "1", At = _now.AddHours(-5), AccountId = 1, CharacterId = 1, ServerId = Here, Nature = KamasNature.Sale, ItemId = FullStone, Quantity = 1, Amount = 700 }]);
        row = Assert.Single(Page().Rows);
        Assert.Equal(("+2 000 net par essai", "", true), (Plain(row.Net), row.Missing, row.IsGain));
        Assert.Equal("2 captures · vues vendues : 1, à 700 en moyenne, la première 2 h 40 après la capture", row.Souls);

        // The same filled stone from another dungeon: whose sale it was is no longer known.
        _passes.Remember(Captured(TestPlay.OtherDungeonId, 7));
        Assert.All(Page().Rows, both => Assert.Equal("Net inconnu", both.Net));
    }

    [Fact]
    public void AKeyOrStoneWithoutAPriceIsNamedAndATryTakenUpMidwayCountsForNoKamas()
    {
        const int Unpriced = 9_690;

        _passes.Remember(Pass(TestPlay.DungeonId, 5, DungeonPassEnd.Done, 2, 2) with { Spent = Count((Unpriced, 1)) });
        _passes.Remember(Pass(TestPlay.OtherDungeonId, 4, DungeonPassEnd.Done, 1, 1) with { IsWhole = false, Kamas = 9_999 });

        var rows = Page().Rows.ToDictionary(row => row.Id);

        Assert.StartsWith("Il manque le prix de : ", rows[TestPlay.DungeonId].Missing, StringComparison.Ordinal);
        Assert.Contains("9690", Plain(rows[TestPlay.DungeonId].Missing).Replace(" ", "", StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.Equal(("Il manque un essai vu depuis la porte", ""), (rows[TestPlay.OtherDungeonId].Missing, rows[TestPlay.OtherDungeonId].Balance));
    }

    [Fact]
    public void EachCauseOfAStopIsToldApart()
    {
        _passes.Remember(Pass(TestPlay.DungeonId, 6, DungeonPassEnd.Door, 0, 5) with { Reason = ActivityRun.CutShort });
        _passes.Remember(Pass(TestPlay.DungeonId, 5, DungeonPassEnd.Rooms, 2, 5) with { Reason = ActivityRun.CutShort, StoppedOn = TestPlay.MapId });
        _passes.Remember(Pass(TestPlay.DungeonId, 4, DungeonPassEnd.Lost, 4, 5));
        _passes.Remember(Pass(TestPlay.DungeonId, 3, DungeonPassEnd.Lost, 1, 5));
        _passes.Remember(Pass(TestPlay.DungeonId, 2, DungeonPassEnd.Done, 5, 5) with { Spent = Count((Stone, 1)) });

        var row = Assert.Single(Page().Rows);

        Assert.Equal("5 essais · 1 réussi · 2 perdus · 1 bloqué dedans · 1 arrêté à la porte · 1 défaite contre le boss · 20 min en moyenne", row.Tries);
        Assert.Equal("Une pierre d'âme a servi sans rien capturer", row.Last[0].Problem);
        Assert.Equal("Défaite dans la salle 2/5", row.Last[1].Problem);
        Assert.Equal("Défaite contre le boss, salle 5/5", row.Last[2].Problem);
        Assert.StartsWith("Entre deux salles (", row.Last[3].Problem, StringComparison.Ordinal);
        Assert.StartsWith("Porte : ", row.Last[4].Problem, StringComparison.Ordinal);
    }

    [Fact]
    public void TheSimpleOnesAreThoseMeasuredSoAndEveryDungeonShowsOnAsking()
    {
        _passes.Remember(Pass(TestPlay.DungeonId, 5, DungeonPassEnd.Done, 2, 2));
        _passes.Remember(Pass(TestPlay.OtherDungeonId, 4, DungeonPassEnd.Done, 1, 1) with { Detours = 1 });

        var page = Page();

        Assert.Equal(2, page.Rows.Count);
        page.Rows.Single(row => row.Id is TestPlay.DungeonId).ToggleCommand.Execute(null);
        page.ShowCommand.Execute(DungeonsViewModel.Simple);

        var simple = Assert.Single(page.Rows);

        // What was unfolded stays so.
        Assert.Equal((TestPlay.DungeonId, true), (simple.Id, simple.IsOpen));
        page.ShowCommand.Execute(DungeonsViewModel.Every);
        Assert.Contains(page.Rows, row => row is { Id: TestPlay.FarDungeonId, Tries: "Jamais essayé", Route: "Parcours inconnu : jamais traversé", Net: "", Missing: "" });
        page.LeastLevel = 20;
        page.MostLevel = 30;
        Assert.Equal([TestPlay.DungeonId], page.Rows.Select(row => row.Id));
    }

    [Fact]
    public async Task ThePageHoldsInEveryLanguage()
    {
        EachCauseOfAStopIsToldApart();
        _passes.Remember(Captured(TestPlay.OtherDungeonId, 7));

        var cut = await HeadlessUnitTestSession.GetOrStartForAssembly(typeof(DungeonsViewModelTests).Assembly).Dispatch(
            () =>
            {
                var cut = new List<string>();

                foreach (var culture in new[] { Localizer.English, Localizer.French, Localizer.Spanish })
                {
                    Localizer.Instance.Use(culture);

                    var page = Page(Localizer.Instance);
                    var view = new DungeonsView { DataContext = page };
                    var window = new Window { Content = view };

                    page.Rows[^1].ToggleCommand.Execute(null);
                    window.Show();
                    cut.AddRange(Layouts.Cut(window, view, $"dungeons-{culture.TwoLetterISOLanguageName}"));
                    window.Close();
                }

                Localizer.Instance.Use(Localizer.English);

                return Task.FromResult(cut);
            },
            TestContext.Current.CancellationToken);

        Assert.Empty(cut);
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
            return new StorageContext(new DbContextOptionsBuilder<StorageContext>().UseSqlite($"Data Source={_path}").Options);
        }
    }
}
