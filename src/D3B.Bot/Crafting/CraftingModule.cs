using D3B.Bot.Activities;
using D3B.Bot.Auctions;
using D3B.Bot.Localization;
using D3B.Bot.Prices;
using D3B.Bot.Runtime;
using D3B.Bot.Settings;
using D3B.Core.Modules;
using D3B.Data;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace D3B.Bot.Crafting;

/// <summary>Crafting: the activity that crafts the items a profile lists, and gets their ingredients (D704).</summary>
/// <remarks>Registers <see cref="CraftActivity"/> as <c>craft</c>, and <see cref="CraftMeans"/> for the activities that need an item. Requires the bots module.</remarks>
public sealed class CraftingModule : IModule
{
    /// <summary>The activity's id in the host's catalogue, which profiles name.</summary>
    public const string ActivityId = "craft";

    /// <summary>The most of each item a profile may craft.</summary>
    public const int MostCrafted = 100_000;

    /// <summary>Registers what the module brings, for a host that builds its services apart, such as a test's.</summary>
    /// <param name="services">The host's services.</param>
    public static void Register(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton<CraftMeans>();
        services.AddActivity<CraftActivity, CraftSettings>(ActivityId, CraftTexts.Text("Name"), Describe);
    }

    /// <summary>Tells what a profile's crafts cost and are worth at the prices known, which the profile editor shows.</summary>
    /// <param name="settings">The settings.</param>
    /// <param name="tables">The installed build's tables.</param>
    /// <param name="prices">The prices.</param>
    /// <returns>The preview, or <see langword="null"/> while no item is chosen.</returns>
    public static SettingsPreview? Preview(CraftSettings settings, GameTables tables, PriceBook prices)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(tables);
        ArgumentNullException.ThrowIfNull(prices);

        if (settings.Items.Count is 0)
            return null;

        var costs = settings.Items.Select(item => CraftCost.Of(tables.Recipes, item.ItemId, prices.Prices) * item.Amount).ToList();

        return new SettingsPreview
        {
            Figures =
            [
                new PreviewFigure(costs.Contains(null) ? GameText.Of(CraftTexts.Text("FigureUnknown")) : GameText.Of(CraftTexts.Text("Figure"), GameTextValue.Number(costs.Sum() ?? 0)), GameText.Of(CraftTexts.Text("FigureCost"))),
                new PreviewFigure(GameText.Of(CraftTexts.Text("Figure"), GameTextValue.Number(prices.WorthOf(settings.Items.Select(item => KeyValuePair.Create(item.ItemId, (long)item.Amount))))), GameText.Of(CraftTexts.Text("FigureWorth"))),
            ],
            Message = settings.Items.FirstOrDefault(item => tables.Recipes.LinesOf(item.ItemId).Length is 0) is { ItemId: > 0 } none ? GameText.Of(CraftTexts.Text("LeftNoRecipe"), GameTextValue.Item(none.ItemId)) : null,
        };
    }

    private static void Describe(ActivitySettingsBuilder<CraftSettings> settings)
    {
        settings.Section(CraftTexts.Text("SectionWhat"), SettingTopic.Goal);
        settings.ItemAmounts(s => s.Items, CraftTexts.Text("Items"), MostCrafted).Help(CraftTexts.Text("ItemsHelp"));
        settings.Rule(s => s.Items.Count > 0, CraftTexts.Text("RuleItems"));
        settings.Choice(s => s.Pace, CraftTexts.Text("Pace"), pace => CraftTexts.Text($"Pace{pace}")).Help(CraftTexts.Text("PaceHelp"));

        settings.Section(CraftTexts.Text("SectionIngredients"), SettingTopic.Bank);
        settings.Flag(s => s.UseBank, CraftTexts.Text("UseBank")).Help(CraftTexts.Text("UseBankHelp"));
        settings.Flag(s => s.CraftIngredients, CraftTexts.Text("CraftIngredients")).Help(CraftTexts.Text("CraftIngredientsHelp"));
        settings.Flag(s => s.Harvest, CraftTexts.Text("Harvest")).Help(CraftTexts.Text("HarvestHelp"));
        settings.Flag(s => s.Fight, CraftTexts.Text("Fight")).Help(CraftTexts.Text("FightHelp"));
        settings.Number(s => s.GatherMinutes, CraftTexts.Text("GatherMinutes"), 5, 600).Help(CraftTexts.Text("GatherMinutesHelp")).VisibleWhen(s => s.Harvest || s.Fight).Advanced();
        settings.Flag(s => s.BankProducts, CraftTexts.Text("BankProducts")).Help(CraftTexts.Text("BankProductsHelp")).VisibleWhen(s => s.UseBank).Advanced();

        settings.Purchases("AllowPurchasesCraftHelp");

        settings.Section(SellTexts.Text("SectionOptions"), SettingTopic.Options);
        settings.Flag(s => s.UseZaaps, SellTexts.Text("UseZaaps")).Help(SellTexts.Text("UseZaapsHelp")).Advanced();

        settings.Preview((s, services, _) => Preview(s, services.GetRequiredService<GameTables>(), services.GetRequiredService<PriceBook>()));
    }

    /// <inheritdoc/>
    public void Build(BotBuilder bot)
    {
        ArgumentNullException.ThrowIfNull(bot);

        bot.AddModule<BotsModule>();
        Register(bot.Services);
    }
}
