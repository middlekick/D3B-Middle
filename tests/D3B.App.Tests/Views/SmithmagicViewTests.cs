using System.Collections.Frozen;
using System.Collections.Immutable;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D3B.App.Hosting;
using D3B.App.Localization;
using D3B.App.ViewModels;
using D3B.App.ViewModels.Smithmagic;
using D3B.App.Views;
using D3B.Bot.Prices;
using D3B.Bot.Smithmagic;
using D3B.Bot.Tests.Runtime;
using D3B.Data.Tests;
using D3B.Protocol.Game;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.App.Tests.Views;

/// <summary>The smithmagic tab, as the window draws it (D671).</summary>
public sealed class SmithmagicViewTests : IAsyncDisposable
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

    private static List<string> TextsOf<TView>(Window window)
        where TView : Control
    {
        Dispatcher.UIThread.RunJobs();

        return [.. window.GetVisualDescendants().OfType<TView>().Single(view => view.IsEffectivelyVisible).GetVisualDescendants().OfType<TextBlock>().Where(block => block.IsEffectivelyVisible).Select(block => block.Text).OfType<string>().Where(text => text.Length > 0)];
    }

    [Fact]
    public async Task TheAmuletShowsItsLinesItsWeightAndTheRunesToPut()
    {
        using var host = await TestHosts.WithQuestsAsync(_play, _directory.Combine("d3b.db"), _play.Tables, _play.World, _game.Texts);
        var prices = host.Services.GetRequiredService<PriceBook>();

        prices.Learn(DateOnly.FromDateTime(_play.Time.GetUtcNow().UtcDateTime), new Dictionary<int, long> { [TestPlay.VitalityRune] = 10, [TestPlay.GreatVitalityRune] = 200, [TestPlay.ActionPointRune] = 9_000, [TestPlay.Amulet] = 50 }.ToFrozenDictionary());

        var (connection, bot) = await _play.EnterAsync(301, TestPlay.MapId);
        var amulet = new ObjectItem { Uid = 5, ItemId = TestPlay.Amulet, Quantity = 1, Effects = { new ObjectEffect { EffectId = TestPlay.VitalityEffect, Value = 45 }, new ObjectEffect { EffectId = TestPlay.PenaltyEffect, Value = 7 } } };

        connection.Server(new InventoryContentEvent { Objects = { new InventoryObject { Item = amulet, Position = 0 }, new InventoryObject { Item = new ObjectItem { Uid = 6, ItemId = TestPlay.Bread, Quantity = 3 }, Position = 63 } } });
        await bot.ProcessedAsync();

        var crushes = host.Services.GetRequiredService<CrushBook>();
        var now = _play.Time.GetUtcNow();
        var runner = await TestHosts.RunningAsync(host);
        var localizer = Localizer.Instance;

        var (shown, left, learnt, items, crushed, remembered) = await HeadlessUnitTestSession.GetOrStartForAssembly(typeof(SmithmagicViewTests).Assembly).Dispatch(() =>
        {
            localizer.Use(Localizer.French);

            var main = new MainViewModel(runner, localizer);
            var window = new MainWindow { DataContext = main, Width = 1440, Height = 900 };

            main.Refresh();
            window.Show();
            main.ShowSmithmagic();
            main.Smithmagic.Percent = 100;

            var better = TextsOf<SmithmagicView>(window);

            Drawings.Draw(window, "smithmagic-fr");
            main.Smithmagic.Lines.Single(line => line.Line.EffectId == TestPlay.ActionPointEffect).IsAimed = false;

            var without = main.Smithmagic.Steps.Select(step => step.Name).ToList();

            main.Smithmagic.ShowTrainingCommand.Execute(true);

            var training = main.Smithmagic.Steps.Select(step => step.Name).ToList();
            var count = main.Smithmagic.Items.Count;

            main.Smithmagic.ShowCrushingCommand.Execute(null);
            main.Smithmagic.Crush.Coefficient = 200;

            var crushing = TextsOf<SmithmagicView>(window);

            Drawings.Draw(window, "crushing-fr");
            crushes.Note(new Crush(0, TestPlay.Amulet, 1, now.AddDays(-2), 1, ImmutableSortedDictionary<int, int>.Empty, 140, 160, ImmutableSortedDictionary<int, int>.Empty, 142, 50));
            crushes.Note(new Crush(401, TestPlay.Amulet, 1, now, 1, ImmutableSortedDictionary<int, int>.Empty, 900, 900, ImmutableSortedDictionary<int, int>.Empty, 9_000, 50));
            crushes.Note(new Crush(0, TestPlay.Amulet, 1, now.AddHours(-3), 1, ImmutableSortedDictionary<int, int>.Empty, 40, 40, ImmutableSortedDictionary<int, int>.Empty, 38, 50));
            main.Refresh();
            main.Smithmagic.Crush.SortCommand.Execute(CrushOrder.Known);

            var known = TextsOf<SmithmagicView>(window);

            Assert.Equal(40, main.Smithmagic.Crush.Coefficient);
            Drawings.Draw(window, "crushing-known-fr");
            localizer.Use(Localizer.English);
            window.Close();

            return Task.FromResult((better, without, training, count, crushing, known));
        }, TestContext.Current.CancellationToken);

        // The bread takes no rune.
        Assert.Equal(1, items);
        Assert.Contains("Poids 9 sur 112 au jet parfait", shown);
        Assert.Contains("41 à 60", shown);
        Assert.Contains("1 × #1557", shown);
        Assert.Contains("3 × #1523", shown);
        Assert.Contains(shown, text => Plain(text).StartsWith("4 runes à poser si toutes passent, environ 9 030 kamas.", StringComparison.Ordinal));
        Assert.Equal(["3 × #1523"], left);
        Assert.Equal(["1 × #1523"], learnt);

        // 94.5 of runes at 100 %, on the action point, 92.6 once the house took its tax: it pays from 54 %, and brings twice as much at 200 %.
        Assert.Contains("rentable dès 54 %", crushed.Select(Plain));
        Assert.Contains("Runes 185 (taxe déduite) − objet 50 = +135 kamas", crushed.Select(Plain));
        Assert.Contains("3. Pose ces runes, dans cet ordre", shown);

        // Nothing is guessed before; then the last of this server's, how it moved, and what both brought, tax paid: 139 - 50, and 37 - 50.
        Assert.Contains("% inconnu", crushed);
        Assert.DoesNotContain("% inconnu", remembered);
        Assert.Contains("40 % (-110 depuis le précédent)", remembered.Select(Plain));
        Assert.Contains("150 %", remembered.Select(Plain));
        Assert.Contains("il y a 3 h", remembered);
        Assert.Contains("2 brisages · bénéfice réel +76 kamas", remembered.Select(Plain));
        Assert.DoesNotContain(remembered, text => text.Contains("900", StringComparison.Ordinal));
        Assert.All(shown.Concat(crushed).Concat(remembered), text => Assert.False(text.StartsWith('[') || text.Contains("Avalonia.Data", StringComparison.Ordinal), text));
    }

    [Fact]
    public async Task TheOwnersGoalsAndBudgetAreKeptAndTheCostIsThatOfTheRunesPut()
    {
        using var host = await TestHosts.WithQuestsAsync(_play, _directory.Combine("d3b.db"), _play.Tables, _play.World, _game.Texts);
        var (connection, bot) = await _play.EnterAsync(301, TestPlay.MapId);
        var amulet = new ObjectItem { Uid = 5, ItemId = TestPlay.Amulet, Quantity = 1, Effects = { new ObjectEffect { EffectId = TestPlay.VitalityEffect, Value = 45 } } };

        host.Services.GetRequiredService<PriceBook>().Learn(DateOnly.FromDateTime(_play.Time.GetUtcNow().UtcDateTime), new Dictionary<int, long> { [TestPlay.VitalityRune] = 10, [TestPlay.ActionPointRune] = 9_000, [TestPlay.Amulet] = 50 }.ToFrozenDictionary());
        connection.Server(new InventoryContentEvent { Objects = { new InventoryObject { Item = amulet, Position = 0 } } });
        await bot.ProcessedAsync();

        var runes = host.Services.GetRequiredService<RuneLog>();
        var crushes = host.Services.GetRequiredService<CrushBook>();
        var server = bot.State.ServerId;
        var now = _play.Time.GetUtcNow();
        var runner = await TestHosts.RunningAsync(host);
        var path = _directory.Combine("app.json");

        RuneAttempt Put(int before, int after, int uid = 5)
        {
            return new RuneAttempt(server, TestPlay.Amulet, uid, TestPlay.VitalityRune, now, ImmutableSortedDictionary<int, int>.Empty.Add(TestPlay.VitalityEffect, before), ImmutableSortedDictionary<int, int>.Empty.Add(TestPlay.VitalityEffect, after), 10);
        }

        await HeadlessUnitTestSession.GetOrStartForAssembly(typeof(SmithmagicViewTests).Assembly).Dispatch(() =>
        {
            var localizer = Localizer.Instance;

            localizer.Use(Localizer.French);

            var main = new MainViewModel(runner, localizer, preferences: AppPreferences.Load(path));
            var window = new MainWindow { DataContext = main, Width = 1440, Height = 900 };
            var page = main.Smithmagic;

            main.Refresh();
            window.Show();
            main.ShowSmithmagic();
            page.AimCommand.Execute(95);

            SmithmagicLineViewModel Line(int effect)
            {
                return page.Lines.Single(line => line.Line.EffectId == effect);
            }

            var typed = Line(TestPlay.VitalityEffect);

            // An emptied field is not a goal; a number typed changes the line in place.
            typed.Typed = null;
            Assert.Equal(59, typed.Goal);
            typed.Typed = 65;
            Assert.Same(typed, Line(TestPlay.VitalityEffect));
            Assert.Equal((true, "→ 65 après les runes"), (page.IsOwn, typed.After));
            typed.PreferCommand.Execute(null);
            Assert.Equal(["4 × #1523", "1 × #1557"], page.Steps.Select(step => step.Name));

            // Over its most, a line may be asked one rune more; the amulet lacks nothing a rune gives.
            page.AimCommand.Execute(80);
            Assert.Equal((false, 56), (page.IsOwn, Line(TestPlay.VitalityEffect).Goal));
            page.Overs.Single(extra => extra.Text.StartsWith("+5 ", StringComparison.Ordinal)).Add.Execute(null);
            Assert.Equal((65, true), (Line(TestPlay.VitalityEffect).Goal, Line(TestPlay.VitalityEffect).IsFirst));
            Assert.Empty(page.Exotics);

            // The budget warns once, before it is gone over, and another amulet's runes are not this one's.
            page.Budget = 25;
            runes.Note(Put(45, 50));
            runes.Note(Put(20, 25, 6));
            main.Refresh();
            Assert.Empty(main.Toasts.Recent);
            runes.Note(Put(50, 40));
            main.Refresh();
            runes.Note(Put(40, 40));
            main.Refresh();
            Assert.Contains("dépasse son budget", Assert.Single(main.Toasts.Recent).Text, StringComparison.Ordinal);
            Assert.Equal("3 runes posées · réussites : 1 · 30 kamas au total", Plain(page.AttemptsText));
            Assert.Equal(["rien n’a changé", "-10 ", "+5 "], page.Attempts.Select(attempt => attempt.Changes.Length > 3 && attempt.Changes[0] is '-' or '+' ? attempt.Changes[..(attempt.Changes.IndexOf(' ') + 1)] : attempt.Changes));
            Assert.True(page.IsOverBudget);

            var kept = AppPreferences.Load(path);

            Assert.Equal((65, 25L), (kept.Aims[TestPlay.Amulet].Goals[TestPlay.VitalityEffect], Assert.Single(kept.RuneBudgets).Value));

            // The pool is never told while nothing proves what the game says of it.
            Assert.Contains(TextsOf<SmithmagicView>(window), text => text.StartsWith("Le puits n’est pas affiché", StringComparison.Ordinal));
            Holds("smithmagic");

            // A coefficient of ten days ago is shown, and not counted on; two readings are no trend.
            crushes.Note(Crushed(200, now.AddDays(-12)));
            crushes.Note(Crushed(90, now.AddDays(-10)));
            main.Refresh();
            page.ShowCrushingCommand.Execute(null);

            var old = page.Crush.Items.Single(item => item.ItemId == TestPlay.Amulet);

            Assert.Equal((false, 100), (old.Known.IsKnown, page.Crush.Coefficient));
            Assert.EndsWith("trop ancien pour compter", old.Known.Detail, StringComparison.Ordinal);
            Assert.EndsWith("trop peu pour une tendance", page.Crush.CurveText, StringComparison.Ordinal);
            page.Crush.SortCommand.Execute(CrushOrder.Known);
            Assert.Empty(page.Crush.Items);

            crushes.Note(Crushed(60, now.AddDays(-1)));
            main.Refresh();
            page.Crush.SortCommand.Execute(CrushOrder.Best);
            Assert.Equal((true, 60), (page.Crush.Items[0].Known.IsKnown, page.Crush.Coefficient));
            Assert.EndsWith("en baisse", page.Crush.CurveText, StringComparison.Ordinal);
            Assert.Equal([0, 1], [page.Crush.Points[0].X, page.Crush.Points[^1].X]);

            // The amulet is the lumberjack's, by the test's recipes.
            Assert.Equal(2, page.Crush.Jobs.Count);
            page.Crush.Job = page.Crush.Jobs[1];
            Assert.Single(page.Crush.Items);
            Holds("crushing");

            localizer.Use(Localizer.English);
            window.Close();

            return Task.FromResult(true);

            void Holds(string name)
            {
                foreach (var language in new[] { Localizer.French, Localizer.English, Localizer.Spanish })
                {
                    localizer.Use(language);
                    main.Refresh();
                    Dispatcher.UIThread.RunJobs();
                    Assert.Empty(Layouts.Cut(window, window.GetVisualDescendants().OfType<SmithmagicView>().Single(view => view.IsEffectivelyVisible), $"{name}-{localizer.Culture.TwoLetterISOLanguageName}"));
                }

                localizer.Use(Localizer.French);
                main.Refresh();
            }

            Crush Crushed(double percent, DateTimeOffset at)
            {
                return new Crush(server, TestPlay.Amulet, 1, at, 1, ImmutableSortedDictionary<int, int>.Empty, percent, percent, ImmutableSortedDictionary<int, int>.Empty, 90, 50);
            }
        }, TestContext.Current.CancellationToken);
    }
}
