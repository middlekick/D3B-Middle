using D3B.Bot.Activities;
using D3B.Bot.Runtime;
using D3B.Bot.Settings;
using D3B.Core.Modules;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.Bot.Auctions;

/// <summary>Auctions: the activity that sells what the bags hold in the auction houses, at the lowest prices shown (D642).</summary>
/// <remarks>Registers <see cref="SellActivity"/> as <c>sell</c>, with its settings. Requires the bots module.</remarks>
public sealed class AuctionsModule : IModule
{
    /// <summary>The activity's id in the host's catalogue, which profiles name.</summary>
    public const string ActivityId = "sell";

    /// <summary>The most of each item a profile may keep.</summary>
    public const int MostKept = 100_000;

    /// <summary>The highest value a profile may ask of a lot, in kamas.</summary>
    public const int HighestLeastLotValue = 100_000_000;

    /// <summary>Registers what the module brings, for a host that builds its services apart, such as a test's.</summary>
    /// <param name="services">The host's services.</param>
    public static void Register(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddActivity<SellActivity, SellSettings>(ActivityId, SellTexts.Text("Name"), Describe);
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
        settings.Section(SellTexts.Text("SectionWhat"));
        settings.Choices(s => s.Houses, SellTexts.Text("Houses"), house => SellTexts.Text($"House{house}")).Help(SellTexts.Text("HousesHelp"));
        settings.ItemTypes(s => s.Types, SellTexts.Text("Types")).Help(SellTexts.Text("TypesHelp"));
        settings.Items(s => s.Items, SellTexts.Text("Items")).Help(SellTexts.Text("ItemsHelp"));
        settings.ItemTypes(s => s.ExcludedTypes, SellTexts.Text("ExcludedTypes")).Help(SellTexts.Text("ExcludedTypesHelp")).Advanced();
        settings.Items(s => s.ExcludedItems, SellTexts.Text("ExcludedItems")).Help(SellTexts.Text("ExcludedItemsHelp")).Advanced();
        settings.Number(s => s.Keep, SellTexts.Text("Keep"), 0, MostKept).Help(SellTexts.Text("KeepHelp")).Advanced();
        settings.Flag(s => s.FromBank, SellTexts.Text("FromBank")).Help(SellTexts.Text("FromBankHelp"));
        settings.Rule(s => s.Houses.Count + s.Types.Count + s.Items.Count > 0, SellTexts.Text("RuleSomething"));

        settings.Section(SellTexts.Text("SectionPrices"));
        settings.Number(s => s.LeastPrice, SellTexts.Text("LeastPrice"), 0, 100).Percent().Help(SellTexts.Text("LeastPriceHelp"));
        settings.Number(s => s.LeastLotValue, SellTexts.Text("LeastLotValue"), 0, HighestLeastLotValue).Help(SellTexts.Text("LeastLotValueHelp")).Advanced();
        settings.Number(s => s.MostLots, SellTexts.Text("MostLots"), 0, AuctionHouses.MostLots).Help(SellTexts.Text("MostLotsHelp")).Advanced();
        settings.Choice(s => s.SmallestLot, SellTexts.Text("SmallestLot"), lot => SellTexts.Text($"Lot{lot}")).Help(SellTexts.Text("SmallestLotHelp")).Advanced();

        settings.Section(SellTexts.Text("SectionOptions"));
        settings.Flag(s => s.DryRun, SellTexts.Text("DryRun")).Help(SellTexts.Text("DryRunHelp"));
        settings.Flag(s => s.UseZaaps, SellTexts.Text("UseZaaps")).Help(SellTexts.Text("UseZaapsHelp")).Advanced();
    }
}
