using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D3B.App.Hosting;
using D3B.App.Localization;
using D3B.App.ViewModels;
using D3B.App.ViewModels.Routes;
using D3B.App.ViewModels.World;
using D3B.App.Views;
using D3B.Bot.Npcs;
using D3B.Bot.Tests.Runtime;
using D3B.Data.Tests;
using D3B.Data.World;
using D3B.Data.WorldMaps;
using D3B.Engine.World;
using D3B.Studio.Assets;
using D3B.Studio.Routes;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.App.Tests.Views;

/// <summary>The map's layers, its limit of five, what the next start finds, and the passages shut to a character (D806, D809).</summary>
public sealed class WorldLayersViewTests : IAsyncDisposable
{
    private const int OpenSubAreaId = 440;
    private const int ShutSubAreaId = 441;

    private readonly TemporaryDirectory _directory = new();
    private readonly TestGameData _game = new();
    private readonly TestPlay _play = TestPlay.WithAMapNoWayLeadsTo("Qf=" + TestPlay.FreeQuestId);

    public async ValueTask DisposeAsync()
    {
        await _play.DisposeAsync();
        _game.Dispose();
        _directory.Dispose();
    }

    // The play's maps in a line on world 1, the shut one alone in a sub-area of its own.
    private static WorldAtlas Atlas()
    {
        MapPosition[] positions =
        [
            .. new[]
            {
                new MapPosition(TestPlay.MapId, 2, 0, OpenSubAreaId, 1, 0, 1u << 3),
                new MapPosition(TestPlay.NorthMapId, 2, 1, OpenSubAreaId, 1, 0, 1u << 3),
                new MapPosition(TestPlay.ShutMapId, 5, 1, ShutSubAreaId, 1, 0, 1u << 3),
            }.OrderBy(position => position.MapId),
        ];

        return new WorldAtlas(positions, new[] { new SubArea(OpenSubAreaId, 110, 1, 10, SubArea.NoZaap, true, 0, 0, 0, 1), new SubArea(ShutSubAreaId, 111, 1, 60, SubArea.NoZaap, true, 0, 0, 1, 1) }, new[] { new Area(1, 101, 0) }, Array.Empty<Waypoint>(), Array.Empty<int>(), new[] { TestPlay.LarvaId, TestPlay.MuldoId });
    }

    private RouteServices Services(AssetLibrary library, IServiceProvider provider)
    {
        var atlas = Atlas();

        return new RouteServices(library, new RoutePlanner(new WorldPathfinder(_play.World.Graph, atlas)), new WorldMapIndex(atlas), TestRouteWorld.Catalog(), atlas, _game.Texts, (_, _, _) => [], TestRouteWorld.Nodes(), Provider: provider);
    }

    [Fact]
    public async Task TheLayersShowWhereThingsAreAndThePassageShutWithItsReasonAndTheNextStartFindsThem()
    {
        using var host = await TestHosts.WithQuestsAsync(_play, _directory.Combine("d3b.db"), _play.Tables, _play.World, _game.Texts);
        var (_, bot) = await _play.EnterAsync(300, TestPlay.MapId);
        var library = host.Services.GetRequiredService<AssetLibrary>();
        var runner = await TestHosts.RunningAsync(host);
        var path = _directory.Combine("app.json");

        host.Services.GetRequiredService<KnownNpcs>().Saw(TestPlay.NorthMapId, -1, TestPlay.WayNpcId, 300, null, _play.Time.GetUtcNow());

        await HeadlessUnitTestSession.GetOrStartForAssembly(typeof(WorldLayersViewTests).Assembly).Dispatch(async () =>
        {
            var localizer = Localizer.Instance;

            localizer.Use(Localizer.French);

            var main = new MainViewModel(runner, localizer, preferences: AppPreferences.Load(path));
            var window = new MainWindow { DataContext = main, Width = 1440, Height = 900 };

            main.Routes.Use(Services(library, host.Services));
            main.Refresh();
            window.Show();
            main.ShowWorld();
            main.Refresh();
            Dispatcher.UIThread.RunJobs();

            var world = main.World;
            WorldLayerViewModel Layer(WorldLayerKind kind)
            {
                return world.Layers.Layers.Single(layer => layer.Kind == kind);
            }

            Layer(WorldLayerKind.Monsters).IsOn = true;

            // One mark in the middle of each sub-area; the search keeps those that hold the monster.
            Assert.Equal([(2, 1), (5, 1)], world.Layers.Visible.Select(mark => (mark.X, mark.Y)));
            Assert.StartsWith("Forêt d'Amakna : ", world.Layers.Visible[0].Name, StringComparison.Ordinal);
            Assert.Equal("2", Layer(WorldLayerKind.Monsters).Count);
            world.Layers.Query = "#54041";
            Assert.Single(world.Layers.Visible);
            world.Layers.Query = "";

            Layer(WorldLayerKind.Npcs).IsOn = true;
            Assert.Contains(world.Layers.Visible, mark => (mark.X, mark.Y) == (2, 1) && mark.Category == "PNJ");

            Layer(WorldLayerKind.Closed).IsOn = true;
            await world.Layers.Seeking;
            main.Refresh();

            // On the map the door leaves, with the quest it asks for, and what lies beyond.
            var shut = Assert.Single(world.Layers.Visible, mark => mark.Category == "Passages fermés");

            Assert.Equal((2, 0), (shut.X, shut.Y));
            Assert.Contains("quête", shut.Name, StringComparison.Ordinal);
            Assert.EndsWith("Derrière : Collines d'Amakna", shut.Name, StringComparison.Ordinal);
            Assert.Equal(1, world.Layers.Visible.Count(mark => world.Layers.Describe(new(D3B.App.Controls.WorldMaps.WorldMapHitKind.Hint, mark.X, mark.Y, -1, -1, mark.Id.ToString(System.Globalization.CultureInfo.InvariantCulture)))?.StartsWith("Passages fermés", StringComparison.Ordinal) is true));

            // Five at most, the points of interest and the zones' color counted among them: a sixth cannot be ticked until one leaves.
            Layer(WorldLayerKind.Quests).IsOn = true;
            Assert.All(world.Shades.Choices.Skip(1), choice => Assert.False(choice.CanChoose));
            world.Hints.ShowHints = false;
            Assert.All(world.Shades.Choices, choice => Assert.True(choice.CanChoose));
            world.Shades.Choose(WorldShadeKind.Kamas);
            Assert.True(world.Layers.IsFull);
            Assert.False(Layer(WorldLayerKind.Achievements).CanChange);
            Layer(WorldLayerKind.Quests).IsOn = false;
            Assert.True(Layer(WorldLayerKind.Achievements).CanChange);

            foreach (var language in new[] { Localizer.French, Localizer.English, Localizer.Spanish })
            {
                localizer.Use(language);
                main.Refresh();
                Dispatcher.UIThread.RunJobs();

                var view = window.GetVisualDescendants().OfType<WorldView>().Single(page => page.IsEffectivelyVisible);
                var name = $"world-layers-{localizer.Culture.TwoLetterISOLanguageName}";

                Assert.Empty(Layouts.Cut(window, view, name));
            }

            window.Close();

            // The studio's window draws no menu here: the page alone, in a plain one.
            var page = new WorldView { DataContext = world };
            var plain = new Window { Content = page, Width = 960, Height = 600 };

            plain.Show();

            foreach (var language in new[] { Localizer.English, Localizer.Spanish, Localizer.French })
            {
                localizer.Use(language);
                main.Refresh();
                Dispatcher.UIThread.RunJobs();

                var button = page.GetVisualDescendants().OfType<Button>().Single(item => item.Name is "LayersButton");

                button.Flyout!.ShowAt(button);
                Dispatcher.UIThread.RunJobs();

                var menu = (Control)((Flyout)button.Flyout).Content!;

                Assert.Subset(menu.GetVisualDescendants().OfType<CheckBox>().Select(box => box.DataContext).ToHashSet(), world.Layers.Layers.ToHashSet<object?>());
                Assert.DoesNotContain(menu.GetVisualDescendants().OfType<TextBlock>(), text => text.IsEffectivelyVisible && text.TextLayout.Width > text.Bounds.Width + 0.5);
                Drawings.Draw(plain, $"world-menu-{localizer.Culture.TwoLetterISOLanguageName}");
                button.Flyout.Hide();
            }

            plain.Close();

            // The next start finds the same layers, and the same color.
            var next = new MainViewModel(runner, localizer, preferences: AppPreferences.Load(path));

            next.Routes.Use(Services(library, host.Services));
            next.Refresh();
            Assert.Equal([WorldLayerKind.Monsters, WorldLayerKind.Npcs, WorldLayerKind.Closed], next.World.Layers.Layers.Where(layer => layer.IsOn).Select(layer => layer.Kind));
            Assert.Equal(WorldShadeKind.Kamas, next.World.Shades.Kind);
            Assert.False(next.World.Hints.ShowHints);

            return true;
        }, TestContext.Current.CancellationToken);
    }
}
