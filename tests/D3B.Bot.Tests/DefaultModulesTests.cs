using D3B.Bot.Archmonsters;
using D3B.Bot.Auctions;
using D3B.Bot.Crafting;
using D3B.Bot.Data;
using D3B.Bot.Dungeons;
using D3B.Bot.Fighting;
using D3B.Bot.Groups;
using D3B.Bot.Harvesting;
using D3B.Bot.Network;
using D3B.Bot.Protocol;
using D3B.Bot.Quests;
using D3B.Bot.Runtime;
using D3B.Bot.Transfers;
using D3B.Bot.TreasureHunts;
using D3B.Bot.Zaaps;
using D3B.Core.Modules;
using Microsoft.Extensions.Hosting;

namespace D3B.Bot.Tests;

public sealed class DefaultModulesTests
{
    [Fact]
    public void TheDataModuleBuildsFirst()
    {
        var bot = new BotBuilder(new HostApplicationBuilderSettings { DisableDefaults = true }).AddModules(new DefaultModules());

        Assert.IsType<DataModule>(bot.Modules[0]);
    }

    [Fact]
    public void TheProtocolModuleBuildsAfterTheDataModule()
    {
        var bot = new BotBuilder(new HostApplicationBuilderSettings { DisableDefaults = true }).AddModules(new DefaultModules());

        Assert.IsType<ProtocolModule>(bot.Modules[1]);
    }

    [Fact]
    public void TheNetworkModuleBuildsAfterTheProtocolModule()
    {
        var bot = new BotBuilder(new HostApplicationBuilderSettings { DisableDefaults = true }).AddModules(new DefaultModules());

        Assert.IsType<NetworkModule>(bot.Modules[2]);
    }

    [Fact]
    public void TheBotsModuleBuildsAfterTheNetworkModule()
    {
        var bot = new BotBuilder(new HostApplicationBuilderSettings { DisableDefaults = true }).AddModules(new DefaultModules());

        Assert.IsType<BotsModule>(bot.Modules[3]);
    }

    [Fact]
    public void TheHarvestingModuleBuildsAfterTheBotsModule()
    {
        var bot = new BotBuilder(new HostApplicationBuilderSettings { DisableDefaults = true }).AddModules(new DefaultModules());

        Assert.IsType<HarvestingModule>(bot.Modules[4]);
    }

    [Fact]
    public void TheFightingModuleBuildsAfterTheHarvestingModule()
    {
        var bot = new BotBuilder(new HostApplicationBuilderSettings { DisableDefaults = true }).AddModules(new DefaultModules());

        Assert.IsType<FightingModule>(bot.Modules[5]);
    }

    [Fact]
    public void TheGroupsModuleBuildsAfterTheFightingModule()
    {
        var bot = new BotBuilder(new HostApplicationBuilderSettings { DisableDefaults = true }).AddModules(new DefaultModules());

        Assert.IsType<GroupsModule>(bot.Modules[6]);
    }

    [Fact]
    public void TheZaapsModuleBuildsAfterTheGroupsModule()
    {
        var bot = new BotBuilder(new HostApplicationBuilderSettings { DisableDefaults = true }).AddModules(new DefaultModules());

        Assert.IsType<ZaapsModule>(bot.Modules[7]);
    }

    [Fact]
    public void TheTransfersModuleBuildsAfterTheZaapsModule()
    {
        var bot = new BotBuilder(new HostApplicationBuilderSettings { DisableDefaults = true }).AddModules(new DefaultModules());

        Assert.IsType<TransfersModule>(bot.Modules[8]);
    }

    [Fact]
    public void TheDungeonsModuleBuildsAfterTheTransfersModule()
    {
        var bot = new BotBuilder(new HostApplicationBuilderSettings { DisableDefaults = true }).AddModules(new DefaultModules());

        Assert.IsType<DungeonsModule>(bot.Modules[9]);
    }

    [Fact]
    public void TheAuctionsModuleBuildsAfterTheDungeonsModule()
    {
        var bot = new BotBuilder(new HostApplicationBuilderSettings { DisableDefaults = true }).AddModules(new DefaultModules());

        Assert.IsType<AuctionsModule>(bot.Modules[10]);
    }

    [Fact]
    public void TheQuestsModuleBuildsAfterTheAuctionsModule()
    {
        var bot = new BotBuilder(new HostApplicationBuilderSettings { DisableDefaults = true }).AddModules(new DefaultModules());

        Assert.IsType<QuestsModule>(bot.Modules[11]);
    }

    [Fact]
    public void TheTreasureHuntsModuleBuildsAfterTheQuestsModule()
    {
        var bot = new BotBuilder(new HostApplicationBuilderSettings { DisableDefaults = true }).AddModules(new DefaultModules());

        Assert.IsType<HuntsModule>(bot.Modules[12]);
    }

    [Fact]
    public void TheCraftingModuleBuildsAfterTheTreasureHuntsModule()
    {
        var bot = new BotBuilder(new HostApplicationBuilderSettings { DisableDefaults = true }).AddModules(new DefaultModules());

        Assert.IsType<CraftingModule>(bot.Modules[13]);
    }

    [Fact]
    public void TheOcreModuleBuildsAfterTheCraftingModule()
    {
        var bot = new BotBuilder(new HostApplicationBuilderSettings { DisableDefaults = true }).AddModules(new DefaultModules());

        Assert.IsType<OcreModule>(bot.Modules[14]);
    }

    [Fact]
    public void TheDataModuleCanBeDisabledWithTheModulesRequiringIt()
    {
        var bot = new BotBuilder(new HostApplicationBuilderSettings { DisableDefaults = true })
            .AddModules(new DefaultModules(), group => group.Disable<OcreModule>().Disable<CraftingModule>().Disable<HuntsModule>().Disable<QuestsModule>().Disable<AuctionsModule>().Disable<DungeonsModule>().Disable<TransfersModule>().Disable<ZaapsModule>().Disable<GroupsModule>().Disable<FightingModule>().Disable<HarvestingModule>().Disable<BotsModule>().Disable<NetworkModule>().Disable<ProtocolModule>().Disable<DataModule>());

        Assert.False(bot.HasModule<DataModule>());
    }

    [Fact]
    public void AModuleRequiringTheDataModuleBuildsItEvenDisabled()
    {
        var bot = new BotBuilder(new HostApplicationBuilderSettings { DisableDefaults = true }).AddModules(new DefaultModules(), group => group.Disable<DataModule>());

        Assert.True(bot.HasModule<DataModule>());
    }
}
