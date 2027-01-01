using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using D3B.App.Controls.WorldMaps;
using D3B.App.Localization;
using D3B.App.ViewModels.Prices;

namespace D3B.App.ViewModels.World;

/// <summary>The zones colored by what they brought, from the very rows of the prices' page: one figure, two places (D807).</summary>
/// <remarks>A place only reckoned is grey, never red: nothing says it is bad. The fewer hours it was played, the paler it is.</remarks>
internal sealed partial class WorldShadesViewModel : ObservableObject
{
    // Half the time walking, or a fight in five lost, is as bad as it gets.
    private const double WorstTravel = 0.5;
    private const double WorstLosses = 0.2;

    private static readonly Color _bad = Color.Parse("#E5484D");
    private static readonly Color _middling = Color.Parse("#F2B84B");
    private static readonly Color _good = Color.Parse("#46C06E");
    private static readonly Color _unplayed = Color.Parse("#A7B0BC");

    private readonly Localizer _localizer;
    private readonly Dictionary<(int X, int Y), string> _said = [];
    private object? _shown;

    /// <summary>Gets what the color can tell.</summary>
    public IReadOnlyList<WorldShadeChoiceViewModel> Choices { get; }

    /// <summary>Gets what it tells.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsOn))]
    public partial WorldShadeKind Kind { get; private set; }

    /// <summary>Gets the zones colored.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<WorldMapShade> Shades { get; private set; } = [];

    /// <summary>Gets how to read the colors.</summary>
    [ObservableProperty]
    public partial string Legend { get; private set; } = "";

    /// <summary>Gets whether the zones are colored.</summary>
    public bool IsOn => Kind is not WorldShadeKind.None;

    /// <summary>Gets or sets what is told when another color is chosen.</summary>
    public Action? Changed { get; set; }

    /// <summary>Initializes a new instance of the <see cref="WorldShadesViewModel"/> class.</summary>
    /// <param name="localizer">The texts.</param>
    public WorldShadesViewModel(Localizer localizer)
    {
        _localizer = localizer;
        Choices = [.. Enum.GetValues<WorldShadeKind>().Select(kind => new WorldShadeChoiceViewModel(kind, Choose))];
        Relabel();
    }

    /// <summary>Gets what a place is worth to the color, or <see langword="null"/> when it was not measured.</summary>
    /// <param name="row">The place, as the prices' page shows it.</param>
    /// <param name="kind">What the color tells.</param>
    /// <returns>It, by the unit of the kind.</returns>
    public static double? ValueOf(FarmZoneViewModel row, WorldShadeKind kind)
    {
        ArgumentNullException.ThrowIfNull(row);

        return !row.IsMeasured ? null : kind switch
        {
            WorldShadeKind.Kamas => row.PerHour,
            WorldShadeKind.Experience => row.Experience,
            WorldShadeKind.Items => row.Items.Values.Sum(),
            WorldShadeKind.Travel => row.Travel,
            WorldShadeKind.Losses => row.Losses,
            _ => null,
        };
    }

    /// <summary>Gets how good a value is, among the best.</summary>
    /// <param name="value">The value.</param>
    /// <param name="best">The best of the places played; unused for a share, which is judged alone.</param>
    /// <param name="kind">What the color tells.</param>
    /// <returns>From 0, red, to 1, green.</returns>
    public static double LevelOf(double value, double best, WorldShadeKind kind)
    {
        return Math.Clamp(kind switch
        {
            WorldShadeKind.Travel => 1 - (value / WorstTravel),
            WorldShadeKind.Losses => 1 - (value / WorstLosses),
            _ => best > 0 ? value / best : 0,
        }, 0, 1);
    }

    /// <summary>Chooses what the color tells.</summary>
    /// <param name="kind">It.</param>
    public void Choose(WorldShadeKind kind)
    {
        if (kind == Kind)
            return;

        Kind = kind;
        Mark();
        Changed?.Invoke();
    }

    /// <summary>Lets a color be chosen or not: not once the map shows as many layers as it can.</summary>
    /// <param name="isFull">Whether it does.</param>
    public void Limit(bool isFull)
    {
        foreach (var choice in Choices)
            choice.CanChoose = IsOn || !isFull || choice.Kind is WorldShadeKind.None;
    }

    /// <summary>Says the choices again once the language changed.</summary>
    public void Relabel()
    {
        foreach (var choice in Choices)
            choice.Name = _localizer[$"WorldShade{choice.Kind}"];

        _shown = null;
        Mark();
    }

    /// <summary>Colors the zones again when a place, a figure or the world shown changed.</summary>
    /// <param name="places">The places of the prices' page.</param>
    /// <param name="world">The world shown.</param>
    /// <param name="squaresOf">Gives a sub-area's squares on it.</param>
    public void Refresh(IReadOnlyList<FarmZoneViewModel> places, int world, Func<int, IReadOnlyList<(int X, int Y)>> squaresOf)
    {
        ArgumentNullException.ThrowIfNull(places);
        ArgumentNullException.ThrowIfNull(squaresOf);

        var shown = (places, world, Kind);

        if (shown.Equals(_shown))
            return;

        _shown = shown;
        _said.Clear();

        if (!IsOn)
        {
            Shades = [];

            return;
        }

        // A dungeon's rooms are on no square of the world.
        var open = places.Where(place => !place.IsDungeon).ToList();
        var best = open.Select(place => ValueOf(place, Kind) ?? 0).DefaultIfEmpty().Max();
        var shades = new List<WorldMapShade>();

        foreach (var place in open)
        {
            var squares = squaresOf(place.Id);

            if (squares.Count is 0)
                continue;

            var value = ValueOf(place, Kind);

            shades.Add(new WorldMapShade(WorldMapShade.SpansOf(squares), value is { } known ? ColorOf(LevelOf(known, best, Kind), place.Trust) : new Color(0x2E, _unplayed.R, _unplayed.G, _unplayed.B)));

            foreach (var square in squares)
                _said[square] = Said(place, value);
        }

        Shades = shades;
    }

    /// <summary>Says what the zone at a square brought.</summary>
    /// <param name="x">The square's x.</param>
    /// <param name="y">The square's y.</param>
    /// <returns>It, or <see langword="null"/> when nothing is known of it or no color shows.</returns>
    public string? Describe(int x, int y)
    {
        return _said.GetValueOrDefault((x, y));
    }

    private static Color ColorOf(double level, ZoneTrust trust)
    {
        var (from, to, share) = level < 0.5 ? (_bad, _middling, level * 2) : (_middling, _good, (level - 0.5) * 2);

        byte Mix(byte a, byte b)
        {
            return (byte)Math.Round(a + ((b - a) * share));
        }

        return new Color(trust switch { ZoneTrust.Reproduced => 0x9A, ZoneTrust.Fair => 0x75, _ => 0x4A }, Mix(from.R, to.R), Mix(from.G, to.G), Mix(from.B, to.B));
    }

    private string Said(FarmZoneViewModel place, double? value)
    {
        if (!place.IsMeasured)
            return _localizer.Format("WorldShadeUnplayed", place.Name, place.PerHourText);

        return value is not { } known ? _localizer.Format("WorldShadeUnknown", place.Name)
            : _localizer.Format("WorldShadeSaid", place.Name, Kind switch
            {
                WorldShadeKind.Kamas => place.PerHourText,
                WorldShadeKind.Travel => _localizer.Format("WorldShadeTravelOf", known.ToString("P0", _localizer.Culture)),
                WorldShadeKind.Losses => _localizer.Format("WorldShadeLossesOf", known.ToString("P0", _localizer.Culture)),
                _ => _localizer.Format($"ZoneGives{(Kind is WorldShadeKind.Items ? ZonePriority.Resource : ZonePriority.Experience)}", known.ToString(known < 10 ? "0.#" : "N0", _localizer.Culture)),
            }, place.TrustText);
    }

    private void Mark()
    {
        foreach (var choice in Choices)
            choice.IsOn = choice.Kind == Kind;

        Legend = IsOn ? _localizer.Format("WorldShadeLegend", _localizer[$"WorldShade{Kind}"]) : "";
    }
}
