using D3B.Bot.Activities;
using D3B.Bot.Fighting;
using D3B.Bot.Fights;
using D3B.Bot.Localization;
using D3B.Bot.Runtime;
using D3B.Bot.Settings;
using D3B.Core.Modules;
using D3B.Data;
using D3B.Data.Quests;
using D3B.Data.World;
using Microsoft.Extensions.DependencyInjection;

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

        services.AddSingleton(provider => new QuestPlanner(provider.GetRequiredService<GameTables>().Quests, provider.GetRequiredService<GameWorld>().Atlas));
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
        settings.Section(QuestTexts.Text("SectionWhat"));
        settings.Choice(s => s.Mode, QuestTexts.Text("Mode"), mode => QuestTexts.Text($"Mode{mode}")).Help(QuestTexts.Text("ModeHelp"));
        settings.QuestCategories(s => s.Categories, QuestTexts.Text("Categories")).Help(QuestTexts.Text("CategoriesHelp")).VisibleWhen(s => s.Mode is QuestMode.Chosen);
        settings.Quests(s => s.Quests, QuestTexts.Text("Quests")).Help(QuestTexts.Text("QuestsHelp")).VisibleWhen(s => s.Mode is QuestMode.Chosen);
        settings.Rule(s => s.Mode is not QuestMode.Chosen || s.Categories.Count + s.Quests.Count > 0, QuestTexts.Text("RuleSomething"));
        settings.Flag(s => s.StartNew, QuestTexts.Text("StartNew")).Help(QuestTexts.Text("StartNewHelp"));
        settings.Flag(s => s.StartPartial, QuestTexts.Text("StartPartial")).Help(QuestTexts.Text("StartPartialHelp")).VisibleWhen(s => s is { Mode: not QuestMode.Almanax, StartNew: true });
        settings.Number(s => s.MostLevel, QuestTexts.Text("MostLevel"), 1, 200);
        settings.Number(s => s.LevelsAbove, QuestTexts.Text("LevelsAbove"), 0, 200).Help(QuestTexts.Text("LevelsAboveHelp"));
        settings.Flag(s => s.UseBank, QuestTexts.Text("UseBank")).Help(QuestTexts.Text("UseBankHelp"));

        settings.Section(QuestTexts.Text("SectionFights"));
        settings.Choice(s => s.Challenges, FightTexts.Text("Challenges"), play => FightTexts.Text($"Challenges{play}")).Help(FightTexts.Text("ChallengesHelp"));
        settings.Challenges(s => s.ChosenChallenges, FightTexts.Text("ChosenChallenges"))
            .Required()
            .Help(FightTexts.Text("ChosenChallengesHelp"))
            .VisibleWhen(s => s.Challenges is ChallengePlay.Chosen);
        settings.Flag(s => s.IgnoreSummons, FightTexts.Text("IgnoreSummons")).Help(FightTexts.Text("IgnoreSummonsHelp"));
        settings.Flag(s => s.Heal, FightTexts.Text("Heal"));
        settings.Number(s => s.HealBelow, FightTexts.Text("HealBelow"), 1, 99).Percent().VisibleWhen(s => s.Heal);
        settings.Items(s => s.Food, FightTexts.Text("Food")).Help(FightTexts.Text("FoodHelp")).VisibleWhen(s => s.Heal).Advanced();
        settings.Flag(s => s.UseZaaps, QuestTexts.Text("UseZaaps")).Advanced();

        settings.Preset("wanted", QuestTexts.Text("PresetWanted"), s => s.Mode = QuestMode.Wanted);
        settings.Preset("almanax", QuestTexts.Text("PresetAlmanax"), s => s.Mode = QuestMode.Almanax);
        settings.Preview((s, services, _) => Preview(s, services.GetRequiredService<GameTables>().Quests, services.GetRequiredService<QuestPlanner>()));
    }
}
