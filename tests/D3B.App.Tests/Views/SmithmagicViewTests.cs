using System.Collections.Frozen;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D3B.App.Localization;
using D3B.App.ViewModels;
using D3B.App.Views;
using D3B.Bot.Prices;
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

        var runner = await TestHosts.RunningAsync(host);
        var localizer = Localizer.Instance;

        var (shown, left, learnt, items, crushed) = await HeadlessUnitTestSession.GetOrStartForAssembly(typeof(SmithmagicViewTests).Assembly).Dispatch(() =>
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
            localizer.Use(Localizer.English);
            window.Close();

            return Task.FromResult((better, without, training, count, crushing));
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

        // 94.5 of runes at 100 %, on the action point: it pays from 53 %, and brings twice as much at 200 %.
        Assert.Contains("rentable dès 53 %", crushed.Select(Plain));
        Assert.Contains("Runes 189 − objet 50 = +139 kamas", crushed.Select(Plain));
        Assert.Contains("3. Pose ces runes, dans cet ordre", shown);
        Assert.All(shown.Concat(crushed), text => Assert.False(text.StartsWith('[') || text.Contains("Avalonia.Data", StringComparison.Ordinal), text));
    }
}
