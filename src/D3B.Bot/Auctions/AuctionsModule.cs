using D3B.Bot.Activities;
using D3B.Bot.Runtime;
using D3B.Bot.Settings;
using D3B.Core.Modules;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.Bot.Auctions;

/// <summary>Auctions: the activities that sell in the auction houses at the lowest prices shown (D642), read their prices (D694) and buy (D702).</summary>
/// <remarks>Registers <see cref="SellActivity"/> as <c>sell</c>, with its settings, and the two others. Requires the bots module.</remarks>
public sealed class AuctionsModule : IModule
{
    /// <summary>The activity's id in the host's catalogue, which profiles name.</summary>
    public const string ActivityId = "sell";

    /// <summary>The id of the reading of the prices (D694).</summary>
    public const string ScanActivityId = "auction-prices";

    /// <summary>The id of the buying activity (D702).</summary>
    public const string BuyActivityId = "buy";

    /// <summary>The most of each item a profile may buy.</summary>
    public const int MostBought = 100_000;

    /// <summary>The most of each item a profile may keep.</summary>
    public const int MostKept = 100_000;

    /// <summary>The highest value a profile may ask of a lot, in kamas.</summary>
    public const int HighestLeastLotValue = 100_000_000;

    /// <summary>The highest level of the items.</summary>
    public const int HighestLevel = 200;

    /// <summary>The longest a price read is not read again, in hours: a week, as long as it stands for the item's price.</summary>
    public const int MostFreshHours = 168;

    /// <summary>Registers what the module brings, for a host that builds its services apart, such as a test's.</summary>
    /// <param name="services">The host's services.</param>
    public static void Register(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddActivity<SellActivity, SellSettings>(ActivityId, SellTexts.Text("Name"), Describe);
        services.AddActivity<PriceScanActivity, PriceScanSettings>(ScanActivityId, SellTexts.Text("ScanName"), Describe);
        services.AddActivity<BuyActivity, BuySettings>(BuyActivityId, SellTexts.Text("BuyName"), Describe);
    }

    /// <inheritdoc/>
    public void Build(BotBuilder bot)
    {
        ArgumentNullException.ThrowIfNull(bot);

        bot.AddModule<BotsModule>();
        Register(bot.Services);
    }

    private static void Describe(ActivitySettingsBuilder<SellSettings> settings)
    {
        settings.Section(SellTexts.Text("SectionWhat"), SettingTopic.Goal);
        settings.Choices(s => s.Houses, SellTexts.Text("Houses"), house => SellTexts.Text($"House{house}")).Help(SellTexts.Text("HousesHelp"));
        settings.ItemTypes(s => s.Types, SellTexts.Text("Types")).Help(SellTexts.Text("TypesHelp"));
        settings.Items(s => s.Items, SellTexts.Text("Items")).Help(SellTexts.Text("ItemsHelp"));
        settings.ItemTypes(s => s.ExcludedTypes, SellTexts.Text("ExcludedTypes")).Help(SellTexts.Text("ExcludedTypesHelp")).Advanced();
        settings.Items(s => s.ExcludedItems, SellTexts.Text("ExcludedItems")).Help(SellTexts.Text("ExcludedItemsHelp")).Advanced();
        settings.Number(s => s.Keep, SellTexts.Text("Keep"), 0, MostKept).Help(SellTexts.Text("KeepHelp")).Advanced();
        settings.Rule(s => s.Houses.Count + s.Types.Count + s.Items.Count > 0, SellTexts.Text("RuleSomething"));

        settings.Section(SellTexts.Text("SectionSources"), SettingTopic.Bank);
        settings.Flag(s => s.FromBags, SellTexts.Text("FromBags"));
        settings.Flag(s => s.FromBank, SellTexts.Text("FromBank")).Help(SellTexts.Text("FromBankHelp"));
        settings.Flag(s => s.FromHavenBag, SellTexts.Text("FromHavenBag")).Help(SellTexts.Text("FromHavenBagHelp"));
        settings.Rule(s => s.FromBags || s.FromBank || s.FromHavenBag, SellTexts.Text("RuleSource"));

        settings.Section(SellTexts.Text("SectionPrices"), SettingTopic.Price);
        settings.Number(s => s.LeastPrice, SellTexts.Text("LeastPrice"), 0, 100).Percent().Help(SellTexts.Text("LeastPriceHelp"));
        settings.Number(s => s.LeastLotValue, SellTexts.Text("LeastLotValue"), 0, HighestLeastLotValue).Help(SellTexts.Text("LeastLotValueHelp")).Advanced();
        settings.Number(s => s.MostLots, SellTexts.Text("MostLots"), 0, AuctionHouses.MostLots).Help(SellTexts.Text("MostLotsHelp")).Advanced();
        settings.Choice(s => s.SmallestLot, SellTexts.Text("SmallestLot"), lot => SellTexts.Text($"Lot{lot}")).Help(SellTexts.Text("SmallestLotHelp")).Advanced();

        settings.Number(s => s.MostQuality, SellTexts.Text("MostQuality"), 1, 100).Percent().Help(SellTexts.Text("MostQualityHelp")).VisibleWhen(s => s.Houses.Contains(AuctionHouseKind.Equipment) || s.Types.Count + s.Items.Count > 0);

        settings.Section(SellTexts.Text("SectionOptions"), SettingTopic.Options);
        settings.Flag(s => s.DryRun, SellTexts.Text("DryRun")).Help(SellTexts.Text("DryRunHelp"));
        settings.Flag(s => s.UseZaaps, SellTexts.Text("UseZaaps")).Help(SellTexts.Text("UseZaapsHelp")).Advanced();
    }

    private static void Describe(ActivitySettingsBuilder<BuySettings> settings)
    {
        settings.Section(SellTexts.Text("BuySectionWhat"), SettingTopic.Goal);
        settings.ItemAmounts(s => s.Items, SellTexts.Text("BuyItems"), MostBought).Help(SellTexts.Text("BuyItemsHelp"));
        settings.Rule(s => s.Items.Count > 0, SellTexts.Text("BuyRuleItems"));
        settings.Purchases("AllowPurchasesBuyHelp");

        settings.Section(SellTexts.Text("SectionOptions"), SettingTopic.Options);
        settings.Flag(s => s.UseZaaps, SellTexts.Text("UseZaaps")).Help(SellTexts.Text("UseZaapsHelp")).Advanced();
    }

    private static void Describe(ActivitySettingsBuilder<PriceScanSettings> settings)
    {
        settings.Section(SellTexts.Text("ScanSectionWhat"), SettingTopic.Goal);
        settings.Choices(s => s.Houses, SellTexts.Text("ScanHouses"), house => SellTexts.Text($"House{house}")).Help(SellTexts.Text("ScanHousesHelp"));
        settings.ItemTypes(s => s.Types, SellTexts.Text("ScanTypes")).Help(SellTexts.Text("ScanTypesHelp"));
        settings.Number(s => s.LeastLevel, SellTexts.Text("ScanLeastLevel"), 1, HighestLevel);
        settings.Number(s => s.MostLevel, SellTexts.Text("ScanMostLevel"), 1, HighestLevel);
        settings.Number(s => s.LeastAverage, SellTexts.Text("ScanLeastAverage"), 0, HighestLeastLotValue).Help(SellTexts.Text("ScanLeastAverageHelp"));
        settings.Rule(s => s.Houses.Count > 0, SellTexts.Text("ScanRuleHouse"));
        settings.Rule(s => s.LeastLevel <= s.MostLevel, SellTexts.Text("ScanRuleLevels"));

        settings.Section(SellTexts.Text("SectionOptions"), SettingTopic.Options);
        settings.Number(s => s.FreshHours, SellTexts.Text("ScanFreshHours"), 0, MostFreshHours).Help(SellTexts.Text("ScanFreshHoursHelp"));
        settings.Flag(s => s.UseZaaps, SellTexts.Text("UseZaaps")).Help(SellTexts.Text("UseZaapsHelp")).Advanced();
    }
}
