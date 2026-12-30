using D3B.Bot.Settings;

namespace D3B.Bot.Auctions;

/// <summary>Describes what a profile lets be spent, the same in every activity that buys (D702).</summary>
public static class PurchaseSection
{
    /// <summary>The highest price or budget a profile may give, in kamas.</summary>
    public const int MostKamas = 1_000_000_000;

    /// <summary>The highest share of the average price, in percent, that of the dearest price judged normal (<see cref="SellActivity.MostTimesAverage"/>).</summary>
    public const int HighestShare = SellActivity.MostTimesAverage * 100;

    /// <summary>Declares the section and its settings.</summary>
    /// <typeparam name="TSettings">The activity's settings.</typeparam>
    /// <param name="settings">The settings' description.</param>
    /// <param name="help">What the first setting's help says, which the activity's purchases are for.</param>
    public static void Purchases<TSettings>(this ActivitySettingsBuilder<TSettings> settings, string help)
        where TSettings : PurchaseSettings, new()
    {
        ArgumentNullException.ThrowIfNull(settings);

        settings.Section(SellTexts.Text("SectionPurchases"), SettingTopic.Price);
        settings.Flag(s => s.AllowPurchases, SellTexts.Text("AllowPurchases")).Help(SellTexts.Text(help));
        settings.Number(s => s.Budget, SellTexts.Text("Budget"), 0, MostKamas).Help(SellTexts.Text("BudgetHelp"));
        settings.Number(s => s.MostShare, SellTexts.Text("MostShare"), 1, HighestShare).Help(SellTexts.Text("MostShareHelp"));
        settings.ItemAmounts(s => s.MostPrices, SellTexts.Text("MostPrices"), MostKamas).Help(SellTexts.Text("MostPricesHelp"));
    }
}
