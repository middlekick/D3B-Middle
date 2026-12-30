using D3B.Bot.Activities;
using D3B.Bot.Auctions;
using D3B.Bot.Fighting;
using D3B.Bot.Fights;
using D3B.Bot.Localization;
using D3B.Bot.Runtime;
using D3B.Bot.Settings;
using D3B.Core.Modules;
using D3B.Data;
using D3B.Data.Quests;
using D3B.Data.Texts;
using D3B.Data.World;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace D3B.Bot.Quests;

/// <summary>Quests: the activity that does the wanted notices, the Almanax's offering, and the quests of the categories chosen (D645, D646).</summary>
/// <remarks>Registers <see cref="QuestActivity"/> as <c>quests</c>, with its settings. Requires the bots module.</remarks>
public sealed class QuestsModule : IModule
{
    /// <summary>The activity's id in the host's catalogue, which profiles name.</summary>
    public const string ActivityId = "quests";

    /// <summary>Registers what the module brings, for a host that builds its services apart, such as a test's.</summary>
    /// <param name="services">The host's services.</param>
    public static void Register(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton<QuestBook>();
        services.AddSingleton(provider => new QuestPlanner(provider.GetRequiredService<GameTables>().Quests, provider.GetRequiredService<GameWorld>().Atlas, provider.GetRequiredService<QuestBook>(), provider.GetRequiredService<GameTables>().Dungeons));
        services.AddSingleton(provider => new QuestGuide(
            new HttpClient { Timeout = TimeSpan.FromSeconds(20) },
            provider.GetRequiredService<GameTables>(),
            provider.GetRequiredService<GameTexts>(),
            provider.GetRequiredService<TimeProvider>(),
            QuestGuide.DefaultDirectory));
        services.AddActivity<QuestActivity, QuestSettings>(ActivityId, QuestTexts.Text("Name"), Describe);
    }

    /// <inheritdoc/>
    public void Build(BotBuilder bot)
    {
        ArgumentNullException.ThrowIfNull(bot);

        bot.AddModule<BotsModule>();
        Register(bot.Services);
    }

    /// <summary>Counts the quests a profile's settings choose, by how much of each the bot does, which the profile editor shows.</summary>
    /// <param name="settings">The settings.</param>
    /// <param name="quests">The pack's quests.</param>
    /// <param name="planner">Who tells how much.</param>
    /// <returns>The preview.</returns>
    public static SettingsPreview Preview(QuestSettings settings, QuestCatalog quests, QuestPlanner planner)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(quests);
        ArgumentNullException.ThrowIfNull(planner);

        if (settings.Mode is QuestMode.Almanax)
            return new SettingsPreview { Message = GameText.Of(QuestTexts.Text("MessageAlmanax")) };

        var counts = quests.Quests.ToArray()
            .Where(quest => quest.Level <= settings.MostLevel && settings.Includes(quest))
            .CountBy(quest => planner.AutomationOf(quest))
            .ToDictionary();

        return new SettingsPreview
        {
            Figures =
            [
                .. Enum.GetValues<QuestAutomation>().Reverse().Select(automation => new PreviewFigure(
                    GameText.Of(QuestTexts.Text("Figure"), GameTextValue.Number(counts.GetValueOrDefault(automation))),
                    GameText.Of(QuestTexts.Text($"Figure{automation}")))),
            ],
            Message = GameText.Of(QuestTexts.Text(settings.Mode is QuestMode.Wanted ? "MessageWanted" : "MessageChosen")),
        };
    }

    private static void Describe(ActivitySettingsBuilder<QuestSettings> settings)
    {
        settings.Section(QuestTexts.Text("SectionWhat"), SettingTopic.Goal);
        settings.Choice(s => s.Mode, QuestTexts.Text("Mode"), mode => QuestTexts.Text($"Mode{mode}")).Help(QuestTexts.Text("ModeHelp"));
        settings.QuestCategories(s => s.Categories, QuestTexts.Text("Categories")).Help(QuestTexts.Text("CategoriesHelp")).VisibleWhen(s => s.Mode is QuestMode.Chosen);
        settings.Quests(s => s.Quests, QuestTexts.Text("Quests")).Help(QuestTexts.Text("QuestsHelp")).VisibleWhen(s => s.Mode is not QuestMode.Almanax);
        settings.Rule(s => s.Mode is not QuestMode.Chosen || s.Categories.Count + s.Quests.Count > 0, QuestTexts.Text("RuleSomething"));
        settings.Flag(s => s.StartNew, QuestTexts.Text("StartNew")).Help(QuestTexts.Text("StartNewHelp"));
        settings.Flag(s => s.TakeTogether, QuestTexts.Text("TakeTogether")).Help(QuestTexts.Text("TakeTogetherHelp")).VisibleWhen(s => s is { Mode: not QuestMode.Almanax, StartNew: true }).Advanced();
        settings.Flag(s => s.StartUnled, QuestTexts.Text("StartUnled")).Help(QuestTexts.Text("StartUnledHelp")).VisibleWhen(s => s is { Mode: QuestMode.Chosen, StartNew: true }).Advanced();
        settings.Flag(s => s.UseGuide, QuestTexts.Text("UseGuide")).Help(QuestTexts.Text("UseGuideHelp")).VisibleWhen(s => s.Mode is QuestMode.Chosen).Advanced();
        settings.Choice(s => s.WhenBlocked, QuestTexts.Text("WhenBlocked"), then => QuestTexts.Text($"WhenBlocked{then}")).Help(QuestTexts.Text("WhenBlockedHelp")).VisibleWhen(s => s.Mode is not QuestMode.Almanax).Advanced();
        settings.Number(s => s.MostBlocked, QuestTexts.Text("MostBlocked"), 0, 20).Help(QuestTexts.Text("MostBlockedHelp")).VisibleWhen(s => s is { Mode: not QuestMode.Almanax, WhenBlocked: QuestBlocking.Next }).Advanced();
        settings.Number(s => s.MostLevel, QuestTexts.Text("MostLevel"), 1, 200);
        settings.Number(s => s.LevelsAbove, QuestTexts.Text("LevelsAbove"), 0, 200).Help(QuestTexts.Text("LevelsAboveHelp")).Advanced();
        settings.Flag(s => s.UseBank, QuestTexts.Text("UseBank")).Help(QuestTexts.Text("UseBankHelp")).Advanced();
        settings.Flag(s => s.Supply, QuestTexts.Text("Supply")).Help(QuestTexts.Text("SupplyHelp")).VisibleWhen(s => s.Mode is not QuestMode.Wanted);

        settings.Purchases("AllowPurchasesQuestHelp");

        settings.Section(FightTexts.Text("SectionFights"), SettingTopic.Fight);
        settings.Number(s => s.HuntMinutes, QuestTexts.Text("HuntMinutes"), 5, 600).Help(QuestTexts.Text("HuntMinutesHelp")).Advanced();
        settings.Choice(s => s.Challenges, FightTexts.Text("Challenges"), play => FightTexts.Text($"Challenges{play}")).Help(FightTexts.Text("ChallengesHelp"));
        settings.Challenges(s => s.ChosenChallenges, FightTexts.Text("ChosenChallenges"))
            .Required()
            .Help(FightTexts.Text("ChosenChallengesHelp"))
            .VisibleWhen(s => s.Challenges is ChallengePlay.Chosen);
        settings.Choice(s => s.Placement, FightTexts.Text("Placement"), choice => FightTexts.Text($"Placement{choice}")).Help(FightTexts.Text("PlacementHelp"));
        settings.Flag(s => s.IgnoreSummons, FightTexts.Text("IgnoreSummons")).Help(FightTexts.Text("IgnoreSummonsHelp")).Advanced();

        settings.Section(FightTexts.Text("SectionCare"), SettingTopic.Care);
        settings.Flag(s => s.Heal, FightTexts.Text("Heal")).Advanced();
        settings.Number(s => s.HealBelow, FightTexts.Text("HealBelow"), 1, 99).Percent().VisibleWhen(s => s.Heal).Advanced();
        settings.Items(s => s.Food, FightTexts.Text("Food")).Help(FightTexts.Text("FoodHelp")).VisibleWhen(s => s.Heal).Advanced();

        settings.Section(FightTexts.Text("SectionJourneys"), SettingTopic.Place);
        settings.Flag(s => s.UseZaaps, QuestTexts.Text("UseZaaps")).Advanced();

        settings.Preset("wanted", QuestTexts.Text("PresetWanted"), s => s.Mode = QuestMode.Wanted);
        settings.Preset("almanax", QuestTexts.Text("PresetAlmanax"), s => s.Mode = QuestMode.Almanax);
        settings.Preview((s, services, _) => Preview(s, services.GetRequiredService<GameTables>().Quests, services.GetRequiredService<QuestPlanner>()));
    }
}
