using D3B.Bot.Activities;
using D3B.Bot.Fighting;
using D3B.Bot.Fights;
using D3B.Bot.Runtime;
using D3B.Bot.Settings;
using D3B.Core.Modules;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.Bot.Dungeons;

/// <summary>Dungeons: the activity that runs the dungeons a profile lists, in turn, from their door to their exit (D520 to D527).</summary>
/// <remarks>Registers <see cref="DungeonActivity"/> as <c>dungeon</c>. Requires the bots module.</remarks>
public sealed class DungeonsModule : IModule
{
    /// <summary>The activity's id in the host's catalogue, which profiles name.</summary>
    public const string ActivityId = "dungeon";

    /// <summary>Registers what the module brings, for a host that builds its services apart, such as a test's.</summary>
    /// <param name="services">The host's services, which hold the installed build's tables.</param>
    public static void Register(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddActivity<DungeonActivity, DungeonSettings>(ActivityId, DungeonTexts.Text("Name"), Describe);
    }

    private static void Describe(ActivitySettingsBuilder<DungeonSettings> settings)
    {
        settings.Section(DungeonTexts.Text("SectionWhat"), SettingTopic.Goal);
        settings.Dungeons(s => s.Dungeons, DungeonTexts.Text("Dungeons")).Help(DungeonTexts.Text("DungeonsHelp"));
        settings.Number(s => s.Runs, DungeonTexts.Text("Runs"), 0, 1_000).Unit(DungeonTexts.Text("RunsUnit")).Help(DungeonTexts.Text("RunsHelp"));
        settings.Flag(s => s.Achievements, DungeonTexts.Text("Achievements")).Help(DungeonTexts.Text("AchievementsHelp"));

        settings.Section(FightTexts.Text("SectionFights"), SettingTopic.Fight);
        settings.Choice(s => s.ChallengeReward, FightTexts.Text("ChallengeReward"), reward => FightTexts.Text($"ChallengeReward{reward}"))
            .Help(FightTexts.Text("ChallengeRewardHelp")).Advanced();
        settings.Choice(s => s.Challenges, FightTexts.Text("Challenges"), play => FightTexts.Text($"Challenges{play}"))
            .Help(FightTexts.Text("ChallengesHelp"));
        settings.Challenges(s => s.ChosenChallenges, FightTexts.Text("ChosenChallenges"))
            .Required()
            .Help(FightTexts.Text("ChosenChallengesHelp"))
            .VisibleWhen(s => s.Challenges is ChallengePlay.Chosen);
        settings.Choice(s => s.Placement, FightTexts.Text("Placement"), choice => FightTexts.Text($"Placement{choice}")).Help(FightTexts.Text("PlacementHelp"));
        settings.Flag(s => s.IgnoreSummons, FightTexts.Text("IgnoreSummons")).Help(FightTexts.Text("IgnoreSummonsHelp")).Advanced();
        settings.Flag(s => s.Mule, DungeonTexts.Text("Mule")).Help(DungeonTexts.Text("MuleHelp")).Advanced();

        settings.Section(DungeonTexts.Text("SectionCare"), SettingTopic.Care);
        settings.Number(s => s.LifeShare, DungeonTexts.Text("LifeShare"), 10, 100).Percent().Help(DungeonTexts.Text("LifeShareHelp"));

        settings.Section(FightTexts.Text("SectionCaptures"), SettingTopic.Capture);
        settings.Flag(s => s.CaptureSouls, DungeonTexts.Text("CaptureSouls")).Help(DungeonTexts.Text("CaptureSoulsHelp"));

        settings.Section(DungeonTexts.Text("SectionBank"), SettingTopic.Bank);
        settings.Flag(s => s.GoOnFull, DungeonTexts.Text("GoOnFull")).Help(DungeonTexts.Text("GoOnFullHelp")).Advanced();
        settings.Flag(s => s.KeepEquipment, DungeonTexts.Text("KeepEquipment")).Help(DungeonTexts.Text("KeepEquipmentHelp")).VisibleWhen(s => !s.GoOnFull).Advanced();

        settings.Section(FightTexts.Text("SectionJourneys"), SettingTopic.Place);
        settings.Flag(s => s.UseZaaps, DungeonTexts.Text("UseZaaps")).Help(DungeonTexts.Text("UseZaapsHelp")).Advanced();

        settings.Section(FightTexts.Text("SectionFailures"), SettingTopic.Failure);
        settings.Flag(s => s.RestartAfterFailure, DungeonTexts.Text("RestartAfterFailure")).Help(DungeonTexts.Text("RestartAfterFailureHelp")).Advanced();

        settings.Rule(s => s.Dungeons.Count > 0, DungeonTexts.Text("RuleDungeons"));
    }

    /// <inheritdoc/>
    public void Build(BotBuilder bot)
    {
        ArgumentNullException.ThrowIfNull(bot);

        bot.AddModule<BotsModule>();
        Register(bot.Services);
    }
}
