using System.Globalization;

namespace D3B.App.Updates;

/// <summary>Something this version says of itself (D763).</summary>
/// <param name="En">It in English.</param>
/// <param name="Fr">It in French.</param>
/// <param name="Es">It in Spanish.</param>
/// <param name="Page">The key of the page it is about, for what is still to be confirmed in game.</param>
internal sealed record ReleaseNote(string En, string Fr, string Es, string? Page = null)
{
    /// <summary>Gets it in a language.</summary>
    /// <param name="culture">The language; English for one not written.</param>
    /// <returns>The text.</returns>
    public string In(CultureInfo culture)
    {
        return culture.TwoLetterISOLanguageName switch
        {
            "fr" => Fr,
            "es" => Es,
            _ => En,
        };
    }
}
