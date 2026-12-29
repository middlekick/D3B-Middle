using System.Globalization;
using D3B.Bot.Activities;
using D3B.Bot.Tests.Runtime;
using D3B.Bot.TreasureHunts;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.Bot.Tests.TreasureHunts;

public sealed class HuntsModuleTests : IAsyncDisposable
{
    private readonly TestPlay _play = new();

    public ValueTask DisposeAsync()
    {
        return _play.DisposeAsync();
    }

    [Fact]
    public async Task TheHuntIsNamedInFrenchReadBackWithItsChoicesAndMadeFromTheHostsServices()
    {
        var services = new ServiceCollection();

        HuntsModule.Register(services);
        services.AddSingleton(_play.World);
        services.AddSingleton(_play.Tables);
        services.AddSingleton<ClueBook>();

        var hunt = Assert.Single(services.Select(descriptor => descriptor.ImplementationInstance).OfType<ActivityDefinition>());

        Assert.Equal(HuntsModule.ActivityId, hunt.Id);
        Assert.Equal("Chasses au trésor", hunt.Name.In(CultureInfo.GetCultureInfo("fr")));

        var read = Assert.IsType<HuntSettings>(hunt.Settings.Read(hunt.Settings.Write(new HuntSettings { Hunts = 3, OpenChests = false, LifeShare = 95, Food = [TestPlay.Bread] })).Settings);

        Assert.Equal((3, false, 95), (read.Hunts, read.OpenChests, read.LifeShare));
        Assert.Equal([TestPlay.Bread], read.Food);

        await using var provider = services.BuildServiceProvider();

        Assert.IsType<HuntActivity>(hunt.Create(provider, read));
    }
}
