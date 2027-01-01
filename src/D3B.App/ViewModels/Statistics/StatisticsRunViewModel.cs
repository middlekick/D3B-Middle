using Avalonia.Media;
using D3B.Bot.Characters;

namespace D3B.App.ViewModels.Statistics;

/// <summary>A run the statistics list: who ran what, when, and how long or how it ended (D146, D327).</summary>
/// <param name="Title">The profile or activity it ran.</param>
/// <param name="Character">The character that ran it.</param>
/// <param name="Span">When it ran: since when, or from when to when.</param>
/// <param name="End">How long it ran, or that it goes on, or failed.</param>
/// <param name="IsLive">Whether it goes on.</param>
/// <param name="IsFailed">Whether it failed.</param>
/// <param name="Initials">What the character's portrait says without its head.</param>
/// <param name="Color">The portrait's colour, its breed's.</param>
/// <param name="Head">The class's head, once known.</param>
/// <param name="Worth">What it is worth in kamas, with those of an hour; empty when nothing says (D656).</param>
/// <param name="Change">How the kamas an hour moved since the last session alike, empty for the first.</param>
/// <param name="IsBetter">Whether they rose.</param>
/// <param name="Best">The items that brought the most, one a line.</param>
internal sealed record StatisticsRunViewModel(string Title, string Character, string Span, string End, bool IsLive, bool IsFailed, string Initials, IBrush Color, IImage? Head, string Worth, string Change, bool IsBetter, string Best)
{
    /// <summary>Gets what the run's second line says: the character and when.</summary>
    public string Detail => Character + " · " + Span;

    /// <summary>Gets the character, by its account and id.</summary>
    public CharacterKey Key { get; init; }

    /// <summary>Gets what puts it beside another session (D783).</summary>
    public SessionPickViewModel? Pick { get; init; }

    /// <summary>Gets how long it lasted and the fights won and lost, such as "2 h 05 · 214 of 215 fights won".</summary>
    public string Figures { get; init; } = "";

    /// <summary>Gets why it ended, or an empty text for one simply done or going on (D673).</summary>
    public string Reason { get; init; } = "";

    /// <summary>Gets everything it said of its end, a line each: its restarts, what it left aside.</summary>
    public string Reasons { get; init; } = "";

    /// <summary>Gets the items that brought the most, on one line.</summary>
    public string BestLine => Best.Replace("\n", " · ", StringComparison.Ordinal);

    /// <summary>Gets whether anything says why it ended.</summary>
    public bool HasReason => Reason.Length > 0;

    /// <summary>Gets whether the session is worth something known.</summary>
    public bool HasWorth => Worth.Length > 0;

    /// <summary>Gets what it would be worth at today's prices, when that is not what it was (D737); else empty.</summary>
    public string Now { get; init; } = "";

    /// <summary>Gets what its figures leave out or estimate; empty when nothing (D740).</summary>
    public string Note { get; init; } = "";
}
