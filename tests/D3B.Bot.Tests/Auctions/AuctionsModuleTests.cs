using System.Globalization;
using D3B.Bot.Activities;
using D3B.Bot.Auctions;
using D3B.Bot.Settings;
using D3B.Bot.Tests.Settings;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.Bot.Tests.Auctions;

public sealed class AuctionsModuleTests
{
    private static ActivityDefinition Sale()
    {
        var services = new ServiceCollection();

        AuctionsModule.Register(services);

        return Assert.Single(services.Select(descriptor => descriptor.ImplementationInstance).OfType<ActivityDefinition>());
    }

    [Fact]
    public void TheSaleIsNamedInFrenchAndLeavesTheKeysInTheBagsUnlessToldOtherwise()
    {
        var sale = Sale();

        Assert.Equal(AuctionsModule.ActivityId, sale.Id);
        Assert.Equal("Vente en hôtel de vente", sale.Name.In(CultureInfo.GetCultureInfo("fr")));
        Assert.Equal([SellSettings.KeyType], new SellSettings().ExcludedTypes);
    }

    [Fact]
    public void AProfileThatChoosesNothingToSellIsRefusedAndOneIsReadBackWithItsChoices()
    {
        var settings = Sale().Settings;

        Assert.Contains(settings.Check(new SellSettings { Houses = [], ExcludedTypes = [] }, TestReferences.Game()), problem => problem.Kind is SettingProblemKind.Rule);

        var written = settings.Write(new SellSettings { Houses = [AuctionHouseKind.Consumables], Types = [38], Keep = 20, SmallestLot = AuctionLotSize.Hundred, LeastPrice = 70, FromBank = true, LeastLotValue = 5_000, MostLots = 10 });
        var read = Assert.IsType<SellSettings>(settings.Read(written).Settings);

        Assert.Equal([AuctionHouseKind.Consumables], read.Houses);
        Assert.Equal([38], read.Types);
        Assert.Equal((20, AuctionLotSize.Hundred, 70), (read.Keep, read.SmallestLot, read.LeastPrice));
        Assert.Equal((true, 5_000, 10), (read.FromBank, read.LeastLotValue, read.MostLots));
    }
}
