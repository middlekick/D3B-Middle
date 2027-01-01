using Avalonia;
using CommunityToolkit.Mvvm.ComponentModel;
using D3B.App.Localization;

namespace D3B.App.ViewModels.Statistics;

/// <summary>The charts of the statistics: each figure of a period, day by day, beside as many days before (D784).</summary>
internal sealed partial class GrowthViewModel : ObservableObject
{
    private readonly Localizer _localizer;
    private IReadOnlyDictionary<GrowthKind, IReadOnlyDictionary<DateOnly, double>> _days = new Dictionary<GrowthKind, IReadOnlyDictionary<DateOnly, double>>();
    private (DateOnly First, DateOnly Last) _period;
    private bool _hasBefore;
    private GrowthKind _kind = GrowthKind.Received;

    /// <summary>Gets each figure, this period's beside the last one's.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<GrowthRowViewModel> Rows { get; private set; } = [];

    /// <summary>Gets the name of what is drawn.</summary>
    [ObservableProperty]
    public partial string Title { get; private set; } = "";

    /// <summary>Gets the period's points, each between 0 and 1.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<Point> Points { get; private set; } = [];

    /// <summary>Gets those of the days before, at the same place.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<Point> Before { get; private set; } = [];

    /// <summary>Gets the highest figure drawn.</summary>
    [ObservableProperty]
    public partial string Most { get; private set; } = "";

    /// <summary>Gets the lowest.</summary>
    [ObservableProperty]
    public partial string Least { get; private set; } = "";

    /// <summary>Gets the period's first day.</summary>
    [ObservableProperty]
    public partial string From { get; private set; } = "";

    /// <summary>Gets its last.</summary>
    [ObservableProperty]
    public partial string To { get; private set; } = "";

    /// <summary>Gets what the two lines are, or why there is nothing to draw.</summary>
    [ObservableProperty]
    public partial string Legend { get; private set; } = "";

    /// <summary>Initializes a new instance of the <see cref="GrowthViewModel"/> class.</summary>
    /// <param name="localizer">The app's texts.</param>
    public GrowthViewModel(Localizer localizer)
    {
        _localizer = localizer;
    }

    // What is owned is a level, told by its last day; all the rest adds up.
    private static bool IsLevel(GrowthKind kind)
    {
        return kind is GrowthKind.Wealth;
    }

    /// <summary>Shows a period beside as many days before it.</summary>
    /// <param name="days">What each day brought, for each figure: a day without a word brought nothing.</param>
    /// <param name="first">The period's first day.</param>
    /// <param name="last">Its last day.</param>
    /// <param name="hasBefore">Whether days before are to be compared with.</param>
    public void Show(IReadOnlyDictionary<GrowthKind, IReadOnlyDictionary<DateOnly, double>> days, DateOnly first, DateOnly last, bool hasBefore)
    {
        _days = days;
        _period = (first, last);
        _hasBefore = hasBefore;
        Rows = [.. Enum.GetValues<GrowthKind>().Select(Row)];
        Trace();
    }

    private (DateOnly First, DateOnly Last) Earlier()
    {
        var length = _period.Last.DayNumber - _period.First.DayNumber + 1;

        return (_period.First.AddDays(-length), _period.First.AddDays(-1));
    }

    private List<(DateOnly Day, double Value)> Within(GrowthKind kind, (DateOnly First, DateOnly Last) period)
    {
        return _days.TryGetValue(kind, out var days) ? [.. days.Where(day => day.Key >= period.First && day.Key <= period.Last).OrderBy(day => day.Key).Select(day => (day.Key, day.Value))] : [];
    }

    // Nothing kept is not nothing earned: it is said as unknown.
    private double? Total(GrowthKind kind, (DateOnly First, DateOnly Last) period)
    {
        var days = Within(kind, period);

        return days.Count is 0 ? null : IsLevel(kind) ? days[^1].Value : days.Sum(day => day.Value);
    }

    private GrowthRowViewModel Row(GrowthKind kind)
    {
        var now = Total(kind, _period);
        var before = _hasBefore ? Total(kind, Earlier()) : null;
        var change = now is { } to && before is > 0 and var from ? (to / from) - 1 : (double?)null;

        return new GrowthRowViewModel(kind, Choose)
        {
            Name = _localizer[$"Growth{kind}"],
            Now = Said(now),
            Before = Said(before),
            Change = change?.ToString("+0%;-0%;0%", _localizer.Culture) ?? "",
            IsBetter = kind is GrowthKind.Spent ? change < 0 : change > 0,
            IsOn = kind == _kind,
        };
    }

    private void Choose(GrowthKind kind)
    {
        _kind = kind;

        foreach (var row in Rows)
            row.IsOn = row.Kind == kind;

        Trace();
    }

    private void Trace()
    {
        var earlier = Earlier();
        var now = Filled(_period);
        var before = _hasBefore ? Filled(earlier) : [];
        var values = now.Concat(before).Select(day => day.Value).DefaultIfEmpty().ToList();
        var (least, most) = (IsLevel(_kind) ? values.Min() : Math.Min(0, values.Min()), values.Max());

        Title = _localizer[$"Growth{_kind}"];
        Points = [.. now.Select(day => Place(day, _period))];
        Before = [.. before.Select(day => Place(day, earlier))];
        (Least, Most) = now.Count + before.Count > 0 ? (Said(least), Said(most)) : ("", "");
        From = _period.First.ToString("d", _localizer.Culture);
        To = _period.Last.ToString("d", _localizer.Culture);
        Legend = now.Count is 0 ? _localizer["GrowthNothing"] : before.Count > 0 ? _localizer["GrowthLegend"] : _localizer["GrowthAlone"];

        Point Place((DateOnly Day, double Value) day, (DateOnly First, DateOnly Last) period)
        {
            var length = period.Last.DayNumber - period.First.DayNumber;

            return new Point(length > 0 ? (day.Day.DayNumber - period.First.DayNumber) / (double)length : 0.5, most > least ? (day.Value - least) / (most - least) : 0.5);
        }
    }

    // A day nothing was earned is drawn at nothing, once something was ever kept; what is owned is known on the days it was counted.
    private List<(DateOnly Day, double Value)> Filled((DateOnly First, DateOnly Last) period)
    {
        var days = Within(_kind, period);

        if (IsLevel(_kind) || days.Count is 0)
            return days;

        var kept = days.ToDictionary(day => day.Day, day => day.Value);
        var opened = _days[_kind].Keys.Min();
        var first = opened > period.First ? opened : period.First;

        return [.. Enumerable.Range(0, period.Last.DayNumber - first.DayNumber + 1).Select(offset => first.AddDays(offset)).Select(day => (day, kept.GetValueOrDefault(day)))];
    }

    private string Said(double? figure)
    {
        return figure?.ToString("N0", _localizer.Culture) ?? "–";
    }
}
