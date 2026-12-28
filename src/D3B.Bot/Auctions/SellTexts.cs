using System.Resources;
using D3B.Bot.Localization;

namespace D3B.Bot.Auctions;

/// <summary>The auctions module's texts, in English, French and Spanish (<c>SellTexts.resx</c>, <c>SellTexts.fr.resx</c>, <c>SellTexts.es.resx</c>), which the app shows in its language (D96).</summary>
public static class SellTexts
{
    /// <summary>Gets the module's resources.</summary>
    public static ResourceManager Resources { get; } = new("D3B.Bot.Auctions.SellTexts", typeof(SellTexts).Assembly);

    /// <summary>Gets one of the module's texts.</summary>
    /// <param name="key">The text's key in the resources.</param>
    /// <returns>The text, in the language the app asks for.</returns>
    public static LocalizedText Text(string key)
    {
        return LocalizedText.From(Resources, key);
    }
}
