using System.Globalization;
using D3B.Bot.Activities;
using D3B.Bot.Fighting;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.Bot.Tests.Fighting;

public sealed class FightingModuleTests
{
    private static ActivityDefinition Fight()
    {
        var services = new ServiceCollection();

        FightingModule.Register(services);

        return Assert.Single(services.Select(descriptor => descriptor.ImplementationInstance).OfType<ActivityDefinition>());
    }

    [Fact]
    public void TheHuntHasACategoryForEachTopicInTheirOrder()
    {
        var sections = Fight().Settings.All.Select(setting => setting.Section?.In(CultureInfo.InvariantCulture)).Distinct().ToList();

        Assert.Equal(["What", "Where", "Fights", "Care", "Captures", "Bank", "If something goes wrong"], sections);
    }

    [Fact]
    public void TheRareSettingsOfTheHuntAreMarkedAdvancedAndTheOthersAreInView()
    {
        var settings = Fight().Settings.All;

        Assert.Equal(
            ["AfterLostFight", "CaptureDragodindes", "CaptureMounts", "CaptureMuldos", "CaptureSouls", "CaptureVolkornes", "ChallengeReward", "Deposit", "Excluded", "FarmAnomalyFragments", "Food", "FullAt", "GoOnFull", "Heal", "HealBelow", "IgnoreSummons", "Insides", "IsolatedMaps", "KeepEquipment", "LeastMonsters", "Mule", "OwnBanking", "RestartAfterFailure", "Rotation", "StopWithoutNet", "UseZaaps", "ZaapSaving"],
            [.. settings.Where(setting => setting.IsAdvanced).Select(setting => setting.Key).Order()]);
        Assert.Equal(
            ["AchievementDungeons", "Achievements", "Area", "Challenges", "ChosenChallenges", "Families", "Goals", "Mode", "Monsters", "MostAchievementLevel", "MostMonsters", "Place", "Placement", "SubAreas", "Zone"],
            [.. settings.Where(setting => !setting.IsAdvanced).Select(setting => setting.Key).Order()]);
    }

    [Fact]
    public void AHuntProfileStoredBeforeItKeepsTheEquipment()
    {
        // The owner's default (D592).
        var read = Assert.IsType<FightSettings>(Fight().Settings.Read("""{ "Deposit": "AllButWorn" }""").Settings);

        Assert.True(read.KeepEquipment);
    }
}
