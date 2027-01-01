using System.ComponentModel;
using System.Globalization;
using D3B.App.Hosting;
using D3B.App.ViewModels.Quests;

namespace D3B.App.ViewModels.Studio;

/// <summary>A page's filters, as they were left at the app's last run (D820).</summary>
/// <remarks>What is typed to search is not one of them: found again the next day, it would show a page with nothing on it.</remarks>
internal static class KeptFilters
{
    /// <summary>Gives a page its filters back, and keeps them from there on.</summary>
    /// <param name="page">The page.</param>
    /// <param name="preferences">Where they are kept, or <see langword="null"/> to keep none.</param>
    /// <param name="name">The page's name there.</param>
    /// <param name="filters">The properties kept: yes or no, a number, or a choice.</param>
    public static void Attach(INotifyPropertyChanged page, AppPreferences? preferences, string name, params string[] filters)
    {
        ArgumentNullException.ThrowIfNull(page);

        if (preferences is null)
            return;

        var held = filters.ToDictionary(filter => filter, filter => page.GetType().GetProperty(filter) ?? throw new ArgumentException($"{page.GetType().Name} has no {filter}.", nameof(filters)));
        var own = held.ToDictionary(pair => pair.Key, pair => Text(pair.Value.GetValue(page)));

        foreach (var (filter, property) in held)
        {
            if (preferences.Filters.TryGetValue($"{name}.{filter}", out var kept) && TryRead(kept, property.PropertyType, out var value))
                property.SetValue(page, value);
        }

        page.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is { } changed && held.TryGetValue(changed, out var property))
                preferences.RememberFilter($"{name}.{changed}", Text(property.GetValue(page)) is var text && text == own[changed] ? null : text);
        };
    }

    /// <summary>Chooses the band of levels kept, where nothing is shown yet.</summary>
    /// <param name="bands">The bands.</param>
    /// <param name="preferences">Where it is kept.</param>
    /// <param name="name">The page's name there.</param>
    public static void ChooseBand(IReadOnlyList<QuestBandViewModel> bands, AppPreferences? preferences, string name)
    {
        if (!int.TryParse(preferences?.Filters.GetValueOrDefault($"{name}.Band"), CultureInfo.InvariantCulture, out var kept) || kept < 0 || kept >= bands.Count)
            return;

        for (var index = 0; index < bands.Count; index++)
            bands[index].IsSelected = index == kept;
    }

    /// <summary>Keeps the band of levels chosen.</summary>
    /// <param name="bands">The bands.</param>
    /// <param name="preferences">Where it is kept.</param>
    /// <param name="name">The page's name there.</param>
    public static void KeepBand(IReadOnlyList<QuestBandViewModel> bands, AppPreferences? preferences, string name)
    {
        var index = bands.TakeWhile(band => !band.IsSelected).Count();

        preferences?.RememberFilter($"{name}.Band", index is 0 ? null : index.ToString(CultureInfo.InvariantCulture));
    }

    private static string Text(object? value)
    {
        return Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
    }

    // A file written by hand, or by an older app, may say anything.
    private static bool TryRead(string text, Type type, out object? value)
    {
        value = null;

        if (Nullable.GetUnderlyingType(type) is { } inner)
        {
            if (text.Length is 0)
                return true;

            type = inner;
        }

        if (type.IsEnum)
            return Enum.TryParse(type, text, out value) && Enum.IsDefined(type, value);

        try
        {
            value = Convert.ChangeType(text, type, CultureInfo.InvariantCulture);

            return true;
        }
        catch (Exception exception) when (exception is FormatException or OverflowException or InvalidCastException)
        {
            return false;
        }
    }
}
