using System.Globalization;
using System.Text.Json.Serialization;
using D3B.Bot.Localization;

namespace D3B.Storage.Runs;

/// <summary>Something a run said of its end, such as why it failed or a dungeon it left aside, kept so that the app still says it in its language (D673).</summary>
/// <remarks>A text lives in the resources of the version that said it: its formats are kept, the game's values by their ids.</remarks>
/// <param name="Formats">The format in each language, by its two letters.</param>
/// <param name="Values">The values its placeholders name, in order.</param>
public sealed record RunReason(IReadOnlyDictionary<string, string> Formats, IReadOnlyList<GameTextValue> Values)
{
    private static readonly CultureInfo[] _cultures = [CultureInfo.GetCultureInfo("en"), CultureInfo.GetCultureInfo("fr"), CultureInfo.GetCultureInfo("es")];

    /// <summary>Gets the reason's name among its module's texts, by which the app knows what to advise (D770); <see langword="null"/> for one written before, or one with no name.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Cause { get; init; }

    /// <summary>Gets the reason as the bot gave it, in whichever language it is read.</summary>
    [JsonIgnore]
    public GameText Text => new(LocalizedText.Spoken(Formats), [.. Values]);

    /// <summary>Keeps a text.</summary>
    /// <param name="text">The text.</param>
    /// <returns>What to keep of it.</returns>
    public static RunReason Of(GameText text)
    {
        ArgumentNullException.ThrowIfNull(text);

        // French counts 0 as singular, as the app's texts do.
        return new RunReason(
            _cultures.ToDictionary(culture => culture.Name, culture => (text.Many is { } many && text.Count is not 1 && !(text.Count is 0 && culture.Name is "fr") ? many : text.Format).In(culture)),
            [.. text.Values])
        { Cause = text.Format.Key };
    }

    /// <summary>Gets the text again.</summary>
    /// <param name="culture">The language to say it in; English for one not kept.</param>
    /// <returns>The text.</returns>
    public GameText In(CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);

        return new GameText(LocalizedText.Invariant(Formats.GetValueOrDefault(culture.TwoLetterISOLanguageName) ?? Formats["en"]), [.. Values]);
    }
}
