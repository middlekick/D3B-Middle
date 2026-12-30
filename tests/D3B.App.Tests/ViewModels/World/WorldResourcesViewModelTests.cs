using Avalonia.Headless;
using D3B.App.Controls.WorldMaps;
using D3B.App.Localization;
using D3B.App.ViewModels.World;
using D3B.Bot.Interactives;
using D3B.Bot.Tests.Runtime;
using D3B.Data.WorldMaps;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.App.Tests.ViewModels.World;

public sealed class WorldResourcesViewModelTests : IAsyncDisposable
{
    private readonly TestPlay _play = new();
    private readonly GraphicSkills _skills = new();

    public ValueTask DisposeAsync()
    {
        return _play.DisposeAsync();
    }

    private WorldResourcesViewModel Resources()
    {
        var resources = new WorldResourcesViewModel(new Localizer(Localizer.English));

        resources.Use(new ServiceCollection()
            .AddSingleton(_play.Tables)
            .AddSingleton(_play.World)
            .AddSingleton(_play.Places)
            .AddSingleton(_skills)
            .BuildServiceProvider());

        return resources;
    }

    [Fact]
    public async Task AResourceTickedShowsOnTheSquaresThatHoldIt()
    {
        var cancel = TestContext.Current.CancellationToken;

        // The jobs' and the items' pictures are bitmaps, which only a session of the interface makes.
        await HeadlessUnitTestSession.GetOrStartForAssembly(typeof(WorldResourcesViewModelTests).Assembly).Dispatch(async () =>
        {
            _play.World.Atlas.TryGetPosition(TestPlay.MapId, out var position);
            _skills.Remember(TestPlay.TreeGfxId, [TestPlay.TreeSkillId]);

            var resources = Resources();

            resources.UseLayer(position.WorldMap);
            resources.Open();
            await resources.Reading.WaitAsync(TimeSpan.FromSeconds(30), cancel);

            var job = Assert.Single(resources.Jobs);
            var ash = job.Resources.Single(resource => resource.ItemId == TestPlay.Ash);

            // The ash first, asked for at level 1; the chestnut, whose graphic nobody came across, on no map.
            Assert.Equal([1, 20], job.Resources.Select(resource => resource.Level));
            Assert.Equal("–", job.Resources[1].Count);
            Assert.NotEqual("–", ash.Count);
            Assert.Empty(resources.Visible);

            ash.IsOn = true;

            Assert.Contains((position.X, position.Y), resources.Visible.Select(mark => ((short)mark.X, (short)mark.Y)));
            Assert.Equal(1, resources.Ticked);
            Assert.Contains("Level 1", resources.Describe(new WorldMapHit(WorldMapHitKind.Hint, 0, 0, -1, -1, "-1"))!, StringComparison.OrdinalIgnoreCase);

            resources.UseLayer(position.WorldMap + 1);
            Assert.Empty(resources.Visible);

            resources.TickJobCommand.Execute(null);
            Assert.Equal(2, resources.Ticked);
            resources.ClearCommand.Execute(null);
            Assert.False(resources.HasTicked);

            return 0;
        }, cancel);
    }

    [Fact]
    public async Task AMinesOreShowsWhereTheMineIsEnteredThoughAnInsideIsOnNoWorldMap()
    {
        var cancel = TestContext.Current.CancellationToken;

        await HeadlessUnitTestSession.GetOrStartForAssembly(typeof(WorldResourcesViewModelTests).Assembly).Dispatch(async () =>
        {
            _play.World.Atlas.TryGetPosition(TestPlay.InsideMapId, out var inside);
            _skills.Remember(TestPlay.ChestGfxId, [TestPlay.TreeSkillId]);

            Assert.True(inside.WorldMap < 0);
            Assert.True(new WorldMapIndex(_play.World.Atlas).TryPlace(TestPlay.InsideMapId, out var world, out var x, out var y));

            var resources = Resources();

            resources.UseLayer(world);
            resources.Open();
            await resources.Reading.WaitAsync(TimeSpan.FromSeconds(30), cancel);
            resources.Jobs[0].Resources.Single(resource => resource.ItemId == TestPlay.Ash).IsOn = true;

            Assert.Contains((x, y), resources.Visible.Select(mark => (mark.X, mark.Y)));

            return 0;
        }, cancel);
    }
}
