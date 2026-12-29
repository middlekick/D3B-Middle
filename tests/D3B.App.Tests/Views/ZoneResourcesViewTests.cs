using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D3B.App.Controls.WorldMaps;
using D3B.App.Localization;
using D3B.App.ViewModels;
using D3B.App.Views;
using D3B.Bot.Harvesting;
using D3B.Bot.Interactives;
using D3B.Bot.Tests.Runtime;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.App.Tests.Views;

public sealed class ZoneResourcesViewTests
{
    [Fact]
    public async Task ThePropertiesOfAZoneListItsResourcesAndAClickOnOneThenOnTheButtonKeepsItsMaps()
    {
        await using var store = new TestStore();
        await using var play = new TestPlay();

        await store.OpenedAsync();

        var sightings = new HarvestSightings();

        sightings.SeenElements(1, [new(11, 1, TestPlay.Ash, true), new(12, 1, TestPlay.Ash, true)], DateTimeOffset.UnixEpoch);
        sightings.SeenElements(3, [new(31, 2, TestPlay.Chestnut, true)], DateTimeOffset.UnixEpoch);

        using var provider = new ServiceCollection().AddSingleton(new MapStocks(play.Maps, play.Tables, sightings, new GraphicSkills())).AddSingleton(play.Tables).BuildServiceProvider();
        var runner = await TestHosts.RunningAsync(store.Host);
        var result = await HeadlessUnitTestSession.GetOrStartForAssembly(typeof(ZoneResourcesViewTests).Assembly).Dispatch(
            async () =>
            {
                Localizer.Instance.Use(Localizer.English);

                var main = new MainViewModel(runner, Localizer.Instance);

                main.Refresh();
                main.Routes.Use(TestRouteWorld.Services(store.Assets) with { Provider = provider });

                var editor = (await main.Zones.CreateAsync(""))!;

                editor.Tool = WorldMapTool.Region;
                editor.TraceSquare(1, 0, isDrag: false);

                var window = new MainWindow { DataContext = main, Width = 1440, Height = 900 };

                window.Show();
                Dispatcher.UIThread.RunJobs();
                Drawings.Draw(window, "zone-resources");

                var properties = window.GetVisualDescendants().OfType<PropertiesView>().Single(view => view.IsEffectivelyVisible);
                var shown = properties.GetVisualDescendants().OfType<TextBlock>().Where(text => text.IsEffectivelyVisible).Select(text => text.Text).ToList();

                editor.Resources[0].ToggleCommand.Execute(null);
                Dispatcher.UIThread.RunJobs();
                properties.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "KeepResources").Command!.Execute(null);
                Dispatcher.UIThread.RunJobs();
                Drawings.Draw(window, "zone-resources-kept");
                window.Close();

                return (shown, editor.MapCount);
            },
            TestContext.Current.CancellationToken);

        Assert.Contains($"#{TestPlay.Ash}", result.shown);
        Assert.Contains("1 map · 2 spots", result.shown);
        Assert.Equal(1, result.MapCount);
    }
}
