using D3B.App.Hosting;
using D3B.Bot.Activities;
using D3B.Bot.Archmonsters;
using D3B.Bot.Auctions;
using D3B.Bot.Banks;
using D3B.Bot.Crafting;
using D3B.Bot.Fighting;
using D3B.Bot.Groups;
using D3B.Bot.Harvesting;
using D3B.Bot.Hosting;
using D3B.Bot.Ledgers;
using D3B.Bot.Pages;
using D3B.Bot.Prices;
using D3B.Bot.Quests;
using D3B.Bot.Settings;
using D3B.Bot.Tests;
using D3B.Bot.Tests.Runtime;
using D3B.Data;
using D3B.Data.Texts;
using D3B.Data.World;
using D3B.Storage;
using D3B.Studio.Assets;
using D3B.Studio.Behaviors;
using D3B.Studio.Routes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace D3B.App.Tests;

/// <summary>Hosts holding a test's bots, as the app's window reads them.</summary>
internal static class TestHosts
{
    /// <summary>A host of the bots a test plays, with its activities, never started: the window only reads its services.</summary>
    public static IHost Of(TestPlay play, params ActivityDefinition[] activities)
    {
        return Of(play, [], activities);
    }

    /// <summary>A host of the bots a test plays, with its pages and activities, never started.</summary>
    public static IHost Of(TestPlay play, PageDefinition[] pages, params ActivityDefinition[] activities)
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { DisableDefaults = true });

        Register(builder.Services, play);
        builder.Services.AddSingleton(new ActivityCatalog(activities));
        builder.Services.AddSingleton(new PageCatalog(pages));

        return builder.Build();
    }

    /// <summary>A host of the bots a test plays, with its activities, the game's values of a small world and a database of the test's own, opened.</summary>
    public static async Task<IHost> WithStorageAsync(TestPlay play, string path, TestGameData game, params ActivityDefinition[] activities)
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { DisableDefaults = true });

        Register(builder.Services, play);
        builder.Services.AddSingleton(new ActivityCatalog(activities));
        builder.Services.AddSingleton(new PageCatalog([]));
        builder.Services.AddSingleton(game.References);
        builder.Services.AddSingleton(game.Texts);
        builder.Services.AddSingleton<TimeProvider>(play.Time);
        StorageModule.Register(builder.Services, new StorageSettings { Path = path });
        BehaviorsModule.Register(builder.Services, new StudioSettings { Path = Path.Combine(Path.GetDirectoryName(path)!, "studio") });

        var host = builder.Build();

        await PreparedAsync(host);

        return host;
    }

    /// <summary>A host as <see cref="WithStorageAsync"/> gives, with the hunt and the quests, the tables they read among its services (D647).</summary>
    public static async Task<IHost> WithQuestsAsync(TestPlay play, string path, GameTables tables, GameWorld world, GameTexts texts)
    {
        var modules = new ServiceCollection();

        QuestsModule.Register(modules);
        FightingModule.Register(modules);
        OcreModule.Register(modules);
        CraftingModule.Register(modules);
        HarvestingModule.Register(modules);
        AuctionsModule.Register(modules);
        GroupsModule.Register(modules);

        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { DisableDefaults = true });

        Register(builder.Services, play);
        QuestsModule.Register(builder.Services);
        FightingModule.Register(builder.Services);
        OcreModule.Register(builder.Services);
        CraftingModule.Register(builder.Services);
        HarvestingModule.Register(builder.Services);
        AuctionsModule.Register(builder.Services);
        GroupsModule.Register(builder.Services);
        builder.Services.AddSingleton(new ActivityCatalog(modules.Select(descriptor => descriptor.ImplementationInstance).OfType<ActivityDefinition>()));
        builder.Services.AddSingleton(new PageCatalog([]));
        builder.Services.AddSingleton(new GameReferences(world.Atlas, tables.Jobs, tables.Items, world.Graph, monsters: tables.Monsters, achievements: tables.Achievements, quests: tables.Quests));
        builder.Services.AddSingleton(tables);
        builder.Services.AddSingleton(world);
        builder.Services.AddSingleton(texts);
        builder.Services.AddSingleton(play.Maps);
        builder.Services.AddSingleton(new FarmEstimator(world, tables, play.Maps) { LeastMaps = 1 });
        builder.Services.AddSingleton<TimeProvider>(play.Time);
        builder.Services.AddSingleton(new SpendingGate(play.Time));
        StorageModule.Register(builder.Services, new StorageSettings { Path = path });
        BehaviorsModule.Register(builder.Services, new StudioSettings { Path = Path.Combine(Path.GetDirectoryName(path)!, "studio") });

        var host = builder.Build();

        await PreparedAsync(host);

        return host;
    }

    /// <summary>Gets a host ready as it is before it starts: its database, its project.</summary>
    public static async Task PreparedAsync(IHost host)
    {
        foreach (var preparation in host.Services.GetServices<IHostPreparation>())
            Assert.Null(await preparation.PrepareAsync(TestContext.Current.CancellationToken));
    }

    /// <summary>The app's runner of a host that started.</summary>
    public static async Task<HostRunner> RunningAsync(IHost host)
    {
        var runner = new HostRunner(_ => Task.FromResult(new BotHostStart(host, null)));

        runner.Start();
        await Waiting.UntilAsync(() => runner.Status is HostStatus.Running);

        return runner;
    }

    private static void Register(IServiceCollection services, TestPlay play)
    {
        services.AddSingleton(play.Bots);
        services.AddSingleton(new BankingPreferences());
        services.AddSingleton<RouteRuns>();
        services.AddSingleton(play.World);
        services.AddSingleton(play.Places);
        services.AddSingleton(new ClientBuild(TestInstall.Version, null));
    }
}
