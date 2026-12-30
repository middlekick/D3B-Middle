using D3B.Bot.Activities;
using D3B.Bot.Auctions;
using D3B.Bot.Fighting;
using D3B.Bot.Fights;
using D3B.Bot.Inventory;
using D3B.Bot.Runtime;
using D3B.Bot.Settings;
using D3B.Core.Modules;
using D3B.Data;
using D3B.Data.World;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace D3B.Bot.Archmonsters;

/// <summary>Archmonsters and the Dofus Ocre: the activity that gathers the souls "L'éternelle moisson" asks for (D710).</summary>
/// <remarks>Registers <see cref="OcreActivity"/> as <c>ocre</c>, with its settings. Requires the bots module.</remarks>
public sealed class OcreModule : IModule
{
    /// <summary>The activity's id in the host's catalogue, which profiles name.</summary>
    public const string ActivityId = "ocre";

    /// <summary>Registers what the module brings, for a host that builds its services apart, such as a test's.</summary>
    /// <param name="services">The host's services.</param>
    public static void Register(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton<ArchmonsterSightings>();
        services.AddSingleton(provider => new SoulHarvest(provider.GetRequiredService<GameTables>(), provider.GetRequiredService<GameWorld>().Atlas));
        services.AddActivity<OcreActivity, OcreSettings>(ActivityId, OcreTexts.Text("Name"), Describe);
    }

    private static void Describe(ActivitySettingsBuilder<OcreSettings> settings)
    {
        settings.Section(OcreTexts.Text("SectionWhat"), SettingTopic.Goal);
        settings.Choice(s => s.Souls, OcreTexts.Text("Souls"), souls => OcreTexts.Text($"Souls{souls}")).Help(OcreTexts.Text("SoulsHelp"));
        settings.Monsters(s => s.Monsters, OcreTexts.Text("Monsters")).Help(OcreTexts.Text("MonstersHelp")).VisibleWhen(s => s.Souls is not OcreSouls.Guardians);
        settings.Number(s => s.Copies, OcreTexts.Text("Copies"), 1, 1_000).Help(OcreTexts.Text("CopiesHelp")).VisibleWhen(s => s.Souls is not OcreSouls.Guardians && s.Monsters.Count > 0);
        settings.Flag(s => s.Duplicates, OcreTexts.Text("Duplicates")).Help(OcreTexts.Text("DuplicatesHelp")).VisibleWhen(s => s.Souls is not OcreSouls.Guardians);
        settings.Number(s => s.Minutes, OcreTexts.Text("Minutes"), 0, 10_000).Help(OcreTexts.Text("MinutesHelp"));

        settings.Section(OcreTexts.Text("SectionStones"), SettingTopic.Capture);
        settings.Flag(s => s.UseBank, OcreTexts.Text("UseBank")).Help(OcreTexts.Text("UseBankHelp"));
        settings.Number(s => s.Stones, OcreTexts.Text("Stones"), 1, 100).Help(OcreTexts.Text("StonesHelp"));
        settings.Number(s => s.DungeonTries, OcreTexts.Text("DungeonTries"), 1, 20).Help(OcreTexts.Text("DungeonTriesHelp")).VisibleWhen(s => s.Souls is not OcreSouls.Archmonsters);

        settings.Purchases("AllowPurchasesOcreHelp");

        settings.Section(FightTexts.Text("SectionFights"), SettingTopic.Fight);
        settings.Number(s => s.LevelsAbove, OcreTexts.Text("LevelsAbove"), 0, 200).Help(OcreTexts.Text("LevelsAboveHelp"));
        settings.Number(s => s.MostMonsters, FightTexts.Text("MostMonsters"), 1, 8).Unit(FightTexts.Text("MonstersUnit"));
        settings.Choice(s => s.Challenges, FightTexts.Text("Challenges"), play => FightTexts.Text($"Challenges{play}")).Help(FightTexts.Text("ChallengesHelp")).Advanced();
        settings.Challenges(s => s.ChosenChallenges, FightTexts.Text("ChosenChallenges"))
            .Required()
            .Help(FightTexts.Text("ChosenChallengesHelp"))
            .VisibleWhen(s => s.Challenges is ChallengePlay.Chosen);
        settings.Choice(s => s.Placement, FightTexts.Text("Placement"), choice => FightTexts.Text($"Placement{choice}")).Help(FightTexts.Text("PlacementHelp"));
        settings.Flag(s => s.IgnoreSummons, FightTexts.Text("IgnoreSummons")).Help(FightTexts.Text("IgnoreSummonsHelp")).Advanced();

        settings.Section(FightTexts.Text("SectionCare"), SettingTopic.Care);
        settings.Flag(s => s.Heal, FightTexts.Text("Heal")).Advanced();
        settings.Number(s => s.HealBelow, FightTexts.Text("HealBelow"), 10, 95).Percent().VisibleWhen(s => s.Heal).Advanced();
        settings.Items(s => s.Food, FightTexts.Text("Food")).Ordered().OfItemTypes([.. Food.Types]).Help(FightTexts.Text("FoodHelp")).VisibleWhen(s => s.Heal).Advanced();

        settings.Section(FightTexts.Text("SectionJourneys"), SettingTopic.Place);
        settings.Flag(s => s.UseZaaps, FightTexts.Text("UseZaaps")).Help(FightTexts.Text("UseZaapsHelp")).Advanced();

        settings.Section(FightTexts.Text("SectionFailures"), SettingTopic.Failure);
        settings.Flag(s => s.RestartAfterFailure, FightTexts.Text("RestartAfterFailure")).Help(FightTexts.Text("RestartAfterFailureHelp")).Advanced();

        settings.Preset("ocre", OcreTexts.Text("PresetOcre"), _ => { });
        settings.Preset("guardians", OcreTexts.Text("PresetGuardians"), s => s.Souls = OcreSouls.Guardians);
        settings.Preset("archmonsters", OcreTexts.Text("PresetArchmonsters"), s => s.Souls = OcreSouls.Archmonsters);
    }

    /// <inheritdoc/>
    public void Build(BotBuilder bot)
    {
        ArgumentNullException.ThrowIfNull(bot);

        bot.AddModule<BotsModule>();
        Register(bot.Services);
    }
}
