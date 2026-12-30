using D3B.Bot.Activities;
using D3B.Bot.Fighting;
using D3B.Bot.Inventory;
using D3B.Bot.Runtime;
using D3B.Bot.Settings;
using D3B.Core.Modules;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.Bot.TreasureHunts;

/// <summary>Treasure hunts: the activity that takes the classic hunts, finds their clues and beats their chest (D658 to D661).</summary>
/// <remarks>Registers <see cref="HuntActivity"/> as <c>treasure-hunt</c>, with its settings. Requires the bots module.</remarks>
public sealed class HuntsModule : IModule
{
    /// <summary>The activity's id in the host's catalogue, which profiles name.</summary>
    public const string ActivityId = "treasure-hunt";

    /// <summary>Registers what the module brings, for a host that builds its services apart, such as a test's.</summary>
    /// <param name="services">The host's services, which hold the installed build's tables.</param>
    public static void Register(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddActivity<HuntActivity, HuntSettings>(ActivityId, HuntTexts.Text("Name"), Describe);
    }

    private static void Describe(ActivitySettingsBuilder<HuntSettings> settings)
    {
        settings.Section(HuntTexts.Text("SectionWhat"), SettingTopic.Goal);
        settings.Number(s => s.Hunts, HuntTexts.Text("Hunts"), 0, 1_000).Help(HuntTexts.Text("HuntsHelp"));
        settings.Flag(s => s.OpenChests, HuntTexts.Text("OpenChests")).Help(HuntTexts.Text("OpenChestsHelp"));

        settings.Section(HuntTexts.Text("SectionChest"), SettingTopic.Fight);
        settings.Number(s => s.LifeShare, HuntTexts.Text("LifeShare"), 10, 100).Percent().Help(HuntTexts.Text("LifeShareHelp"));
        settings.Items(s => s.Food, FightTexts.Text("Food"))
            .OfItemTypes([.. Food.Types])
            .Help(FightTexts.Text("FoodHelp")).Advanced();
        settings.Choice(s => s.Placement, FightTexts.Text("Placement"), choice => FightTexts.Text($"Placement{choice}")).Help(FightTexts.Text("PlacementHelp"));
        settings.Flag(s => s.IgnoreSummons, FightTexts.Text("IgnoreSummons")).Help(FightTexts.Text("IgnoreSummonsHelp")).Advanced();
        settings.Flag(s => s.UseZaaps, HuntTexts.Text("UseZaaps")).Advanced();
    }

    /// <inheritdoc/>
    public void Build(BotBuilder bot)
    {
        ArgumentNullException.ThrowIfNull(bot);

        bot.AddModule<BotsModule>();
        Register(bot.Services);
    }
}
