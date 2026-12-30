using System.Collections.Frozen;
using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.App.Localization;
using D3B.App.ViewModels.Characters;
using D3B.App.ViewModels.Prices;
using D3B.Bot.Activities;
using D3B.Bot.Characters;
using D3B.Bot.Localization;
using D3B.Bot.Prices;
using D3B.Data;
using D3B.Data.Icons;
using D3B.Data.Texts;
using D3B.Data.World;
using D3B.Storage.Accounts;
using D3B.Storage.Runs;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.App.ViewModels.Statistics;

/// <summary>The statistics, in the bottom panel: what the runs D3B kept brought, by character and period (D146, D327).</summary>
/// <remarks>
/// The resources, the time, the rate an hour and the levels gained; each resource with its icon and rate; the fights won and
/// lost, the deaths, and the experience and kamas they gave, by hour of the runs that fought (D505); and the runs, the latest
/// first. Made again only once the runs, the filters or the language changed.
/// </remarks>
internal sealed partial class StatisticsViewModel : ObservableObject
{
    private const int LatestCount = 5;
    private const int DayCount = 14;
    private const double DayHeight = 90;

    private RunBook? _book;
    private GameTextFormatter? _says;
    private GameIcons? _icons;
    private AccountBook? _accounts;
    private PriceBook? _prices;
    private FrozenDictionary<int, long>? _priced;
    private TimeProvider _time = TimeProvider.System;
    private int _version = -1;
    private CultureInfo? _culture;
    private CharacterKey? _character;
    private bool _changed = true;
    private bool _rebuilding;
    private (int Version, FrozenDictionary<int, long>? Prices, CultureInfo Culture)? _latestRead;

    /// <summary>Gets the app's texts.</summary>
    public Localizer Localizer { get; }

    /// <summary>Gets every character the runs name, every one first.</summary>
    public ObservableCollection<StatisticsCharacterViewModel> Characters { get; } = [];

    /// <summary>Gets the resources the runs counted brought, the most first.</summary>
    public ObservableCollection<StatisticsResourceViewModel> Resources { get; } = [];

    /// <summary>Gets the experience and kamas the runs' fights gave, and by hour of the runs that fought (D505).</summary>
    public ObservableCollection<SessionFigureViewModel> FightFigures { get; } = [];

    /// <summary>Gets the figures at the top: the kamas, those of an hour, the time and the fights (D687).</summary>
    [ObservableProperty]
    public partial IReadOnlyList<StatisticsTileViewModel> Tiles { get; private set; } = [];

    /// <summary>Gets what each of the last days brought, the oldest first; none over a single day.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDays))]
    public partial IReadOnlyList<StatisticsDayViewModel> Days { get; private set; } = [];

    /// <summary>Gets the profiles played, the one that brings the most an hour first.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<StatisticsProfileViewModel> Profiles { get; private set; } = [];

    /// <summary>Gets the runs counted, the latest first.</summary>
    public ObservableCollection<StatisticsRunViewModel> Runs { get; } = [];

    /// <summary>Gets the last sessions, whoever ran them, the latest first (D675).</summary>
    [ObservableProperty]
    public partial IReadOnlyList<StatisticsRunViewModel> Latest { get; private set; } = [];

    /// <summary>Gets each character's last session, or the one it runs (D675).</summary>
    public IReadOnlyDictionary<CharacterKey, StatisticsRunViewModel> LastOf { get; private set; } = new Dictionary<CharacterKey, StatisticsRunViewModel>();

    /// <summary>Gets which runs the page counts, by when they began.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsToday), nameof(IsWeek), nameof(IsAll), nameof(ShowsAllRuns))]
    public partial StatisticsPeriod Period { get; private set; } = StatisticsPeriod.Today;

    /// <summary>Gets or sets the character whose runs are counted, or every one.</summary>
    [ObservableProperty]
    public partial StatisticsCharacterViewModel? SelectedCharacter { get; set; }

    /// <summary>Gets how many resources the runs brought.</summary>
    [ObservableProperty]
    public partial string ResourcesValue { get; private set; } = "";

    /// <summary>Gets how long the runs ran.</summary>
    [ObservableProperty]
    public partial string TimeValue { get; private set; } = "";

    /// <summary>Gets how many resources an hour.</summary>
    [ObservableProperty]
    public partial string RateValue { get; private set; } = "";

    /// <summary>Gets how many levels the professions gained.</summary>
    [ObservableProperty]
    public partial string LevelsValue { get; private set; } = "";

    /// <summary>Gets which professions gained levels, from and to.</summary>
    [ObservableProperty]
    public partial string LevelsDetail { get; private set; } = "";

    /// <summary>Gets the fights won and lost and the deaths, beside the fights' title.</summary>
    [ObservableProperty]
    public partial string FightsSummary { get; private set; } = "";

    /// <summary>Gets whether a run counted fought, so that what its fights gave shows.</summary>
    [ObservableProperty]
    public partial bool HasFights { get; private set; }

    /// <summary>Gets whether the host keeps runs: its database opened.</summary>
    [ObservableProperty]
    public partial bool IsAvailable { get; private set; }

    /// <summary>Gets whether no run is counted.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsAllRuns))]
    public partial bool IsEmpty { get; private set; } = true;

    /// <summary>Gets whether the period has days to compare.</summary>
    public bool HasDays => Days.Count > 0;

    /// <summary>Gets whether the page counts today's runs.</summary>
    public bool IsToday => Period is StatisticsPeriod.Today;

    /// <summary>Gets the resources, the time and the rate an hour, beside the resources' title.</summary>
    [ObservableProperty]
    public partial string Summary { get; private set; } = "";

    /// <summary>Gets whether the page counts the last 7 days' runs.</summary>
    public bool IsWeek => Period is StatisticsPeriod.Week;

    /// <summary>Gets whether the page counts every run.</summary>
    public bool IsAll => Period is StatisticsPeriod.All;

    /// <summary>Gets whether the empty statistics offer every run, the period holding none (D543).</summary>
    public bool ShowsAllRuns => IsEmpty && !IsAll;

    /// <summary>Initializes a new instance of the <see cref="StatisticsViewModel"/> class.</summary>
    /// <param name="localizer">The app's texts.</param>
    public StatisticsViewModel(Localizer localizer)
    {
        Localizer = localizer;
    }

    /// <summary>Reads the runs again, in the language chosen.</summary>
    /// <param name="services">The host's services, once it runs.</param>
    public void Refresh(IServiceProvider? services)
    {
        Attach(services);
        if (_book is null || (!_changed && _book.Version == _version && ReferenceEquals(_prices?.Prices, _priced) && Localizer.Culture.Equals(_culture)))
            return;

        _version = _book.Version;
        _priced = _prices?.Prices;
        _culture = Localizer.Culture;
        _changed = false;
        Rebuild(_book.Runs);
    }

    /// <summary>Reads the last sessions again, whichever tab shows: the home page's (D675).</summary>
    /// <param name="services">The host's services, once it runs.</param>
    public void RefreshLatest(IServiceProvider? services)
    {
        Attach(services);

        if (_book is null || (_latestRead is { } read && read.Version == _book.Version && ReferenceEquals(read.Prices, _prices?.Prices) && Localizer.Culture.Equals(read.Culture)))
            return;

        _latestRead = (_book.Version, _prices?.Prices, Localizer.Culture);

        var now = _time.GetLocalNow();
        var runs = _book.Runs;

        Latest = [.. runs.Take(LatestCount).Select(run => RunOf(run, now, runs))];
        LastOf = runs.DistinctBy(run => new CharacterKey(run.AccountId, run.CharacterId)).ToDictionary(run => new CharacterKey(run.AccountId, run.CharacterId), run => RunOf(run, now, runs));
    }

    private void Attach(IServiceProvider? services)
    {
        if (services is not null && _book is null)
        {
            _book = services.GetService<RunBook>();
            _time = services.GetService<TimeProvider>() ?? TimeProvider.System;
            _says = new GameTextFormatter(Localizer, services.GetService<GameWorld>(), services.GetService<GameTexts>(), services.GetService<GameTables>());
            _icons = GameIcons.Of(services.GetService<GameTables>());
            _accounts = services.GetService<AccountBook>();
            _prices = services.GetService<PriceBook>();
            IsAvailable = _book is not null;
        }
    }

    private static long TotalOf(RunRecord run)
    {
        return run.Items.Values.Sum();
    }

    private static string TitleOf(RunRecord run)
    {
        return run.Title is { Length: > 0 } named ? named : run.Activity;
    }

    private static double? PerHour(long kamas, TimeSpan time)
    {
        return time >= TimeSpan.FromMinutes(1) ? Math.Round(kamas / time.TotalHours) : null;
    }

    private static TimeSpan DurationOf(RunRecord run)
    {
        var duration = (run.EndedAt ?? run.LastAt) - run.StartedAt;

        return duration > TimeSpan.Zero ? duration : TimeSpan.Zero;
    }

    private void Rebuild(IReadOnlyList<RunRecord> all)
    {
        RebuildCharacters(all);

        var now = _time.GetLocalNow();
        var runs = all.Where(run => (_character is not { } key || (run.AccountId == key.AccountId && run.CharacterId == key.CharacterId)) && IsIn(run, now)).ToList();
        var culture = Localizer.Culture;
        var total = runs.Sum(TotalOf);
        var time = TimeSpan.FromTicks(runs.Sum(run => DurationOf(run).Ticks));
        var hours = time.TotalHours;

        IsEmpty = runs.Count is 0;
        ResourcesValue = total.ToString("N0", culture);
        TimeValue = DurationText(time);
        RateValue = hours >= 1.0 / 60 ? Localizer.Format("StatisticsRate", Math.Round(total / hours).ToString("N0", culture)) : Localizer["StatisticsNone"];

        var jobs = runs.SelectMany(run => run.Jobs).GroupBy(job => job.JobId).Select(job => (JobId: job.Key, From: job.Min(gained => gained.FromLevel), To: job.Max(gained => gained.ToLevel))).Where(job => job.To > job.From).ToList();

        var levels = jobs.Sum(job => job.To - job.From);

        Summary = string.Join(" · ", ResourcesValue, TimeValue, RateValue);
        LevelsValue = Localizer.Format(levels == 1 ? "StatisticsLevelsOne" : "StatisticsLevels", levels);
        LevelsDetail = string.Join(", ", jobs.Select(job => Localizer.Format("StatisticsLevelsOf", _says?.Name(GameTextValue.Job(job.JobId)) ?? job.JobId.ToString(culture), job.From, job.To)));

        Resources.Clear();

        var counts = runs.SelectMany(run => run.Items).GroupBy(pair => pair.Key).Select(pair => (Item: pair.Key, Count: pair.Sum(each => each.Value))).OrderByDescending(pair => WorthOf(pair.Item, pair.Count)).ThenByDescending(pair => pair.Count).ThenBy(pair => pair.Item).ToList();
        var most = counts.Count > 0 ? counts.Max(pair => pair.Count) : 0;
        var dearest = counts.Count > 0 ? WorthOf(counts[0].Item, counts[0].Count) : 0;

        foreach (var (item, count) in counts)
        {
            var rate = hours >= 1.0 / 60 ? Localizer.Format("StatisticsRate", Math.Round(count / hours).ToString("N0", culture)) : null;

            Resources.Add(new StatisticsResourceViewModel(_icons?.Item(item), _says?.Item(item) ?? item.ToString(culture), count.ToString("N0", culture), rate, dearest > 0 ? 100.0 * WorthOf(item, count) / dearest : most > 0 ? 100.0 * count / most : 0, WorthOf(item, count) is > 0 and var each ? Localizer.Format("PricesKamas", each.ToString("N0", culture)) : null));
        }

        RebuildFights(runs);
        RebuildOverview(runs, now, time);
        Runs.Clear();

        foreach (var run in runs)
            Runs.Add(RunOf(run, now, all));
    }

    // The figures at the top, the days and the profiles: the answers looked for first (D687).
    private void RebuildOverview(List<RunRecord> runs, DateTimeOffset now, TimeSpan time)
    {
        var culture = Localizer.Culture;
        var kamas = runs.Sum(run => run.Kamas);
        var loot = runs.Sum(LootOf);
        var (won, lost) = (runs.Sum(run => run.FightsWon), runs.Sum(run => run.FightsLost));

        Tiles =
        [
            new StatisticsTileViewModel(Localizer["StatisticsKamas"], (kamas + loot).ToString("N0", culture), Localizer.Format("StatisticsKamasDetail", loot.ToString("N0", culture), kamas.ToString("N0", culture))),
            new StatisticsTileViewModel(Localizer["StatisticsPerHour"], PerHour(kamas + loot, time)?.ToString("N0", culture) ?? "–", Localizer.Format("StatisticsPerHourDetail", ResourcesValue)),
            new StatisticsTileViewModel(Localizer["StatisticsTime"], TimeValue, Localizer.Plural("StatisticsSessionCount", runs.Count)),
            new StatisticsTileViewModel(Localizer["StatisticsFightsWon"], won.ToString("N0", culture), won + lost > 0 ? Localizer.Format("StatisticsFightsDetail", (won / (double)(won + lost)).ToString("P0", culture), lost.ToString("N0", culture), runs.Sum(run => run.Deaths).ToString("N0", culture)) : ""),
        ];

        var profiles = runs.GroupBy(TitleOf)
            .Select(group => (Name: group.Key, Runs: group.ToList(), Time: TimeSpan.FromTicks(group.Sum(run => DurationOf(run).Ticks))))
            .Select(group => (group.Name, group.Runs, group.Time, Rate: PerHour(group.Runs.Sum(run => run.Kamas + LootOf(run)), group.Time) ?? 0))
            .OrderByDescending(group => group.Rate)
            .ToList();
        var best = Math.Max(1, profiles.Count > 0 ? profiles[0].Rate : 0);

        Profiles = [.. profiles.Select(group => new StatisticsProfileViewModel(group.Name, group.Rate > 0 ? Localizer.Format("PricesPerHour", group.Rate.ToString("N0", culture)) : "–", $"{Localizer.Plural("StatisticsSessionCount", group.Runs.Count)} · {DurationText(group.Time)}{FightsOf(group.Runs.Sum(run => run.FightsWon), group.Runs.Sum(run => run.FightsLost))}", Math.Max(0, 100 * group.Rate / best)))];

        if (IsToday || runs.Count is 0)
        {
            Days = [];

            return;
        }

        var first = Enumerable.Range(0, IsWeek ? 7 : DayCount).Select(back => now.Date.AddDays(-back)).Reverse().ToList();
        var days = first.Select(day => runs.Where(run => run.StartedAt.ToOffset(now.Offset).Date == day).ToList()).ToList();
        var worths = days.ConvertAll(day => day.Sum(run => run.Kamas + LootOf(run)));
        var most = Math.Max(1, worths.Max());

        Days = [.. first.Select((day, index) => new StatisticsDayViewModel(day.ToString("ddd d", culture), worths[index] > 0 ? Math.Max(2, DayHeight * worths[index] / most) : 0, $"{day.ToString("D", culture)}\n{Localizer.Format("PricesKamas", worths[index].ToString("N0", culture))} · {DurationText(TimeSpan.FromTicks(days[index].Sum(run => DurationOf(run).Ticks)))}"))];
    }

    private long LootOf(RunRecord run)
    {
        return run.Items.Sum(pair => WorthOf(pair.Key, pair.Value));
    }

    private string FightsOf(int won, int lost)
    {
        return won + lost > 0 ? " · " + Localizer.Format("StatisticsRunFights", won, won + lost) : "";
    }

    private long WorthOf(int item, long count)
    {
        return count * (_priced?.GetValueOrDefault(item) ?? 0);
    }

    private string KamasText(long kamas, double? perHour)
    {
        var culture = Localizer.Culture;
        var total = Localizer.Format("PricesKamas", kamas.ToString("N0", culture));

        return perHour is { } rate ? total + " · " + Localizer.Format("PricesPerHour", Math.Round(rate).ToString("N0", culture)) : total;
    }

    // The session's kamas, those of an hour, and how they moved since the last one alike (D656).
    private (string Worth, string Change, bool IsBetter, string Best) BalanceOf(RunRecord run, IReadOnlyList<RunRecord> all)
    {
        if (_prices is not { Prices.Count: > 0 } prices || SessionBalance.Of(run, all, prices) is not { Kamas: > 0 } balance)
            return ("", "", false, "");

        var culture = Localizer.Culture;

        return (
            KamasText(balance.Kamas, balance.PerHour),
            balance.Change is { } change ? Localizer.Format("StatisticsChange", change.ToString("+0%;-0%;0%", culture)) : "",
            balance.Change >= 0,
            string.Join("\n", balance.Best.Select(best => $"{_says?.Item(best.ItemId) ?? best.ItemId.ToString(culture)} : {Localizer.Format("PricesKamas", best.Worth.ToString("N0", culture))}")));
    }

    private void RebuildFights(List<RunRecord> runs)
    {
        // By hour of the runs that fought: a harvest's hours beside a hunt's would hide what the hunt gives.
        var fought = runs.Where(run => run.FightsWon + run.FightsLost > 0).ToList();
        var hours = TimeSpan.FromTicks(fought.Sum(run => DurationOf(run).Ticks)).TotalHours;

        HasFights = fought.Count > 0;
        FightsSummary = Localizer.Format("StatisticsFightsSummary", fought.Sum(run => run.FightsWon), fought.Sum(run => run.FightsLost), fought.Sum(run => run.Deaths));
        FightFigures.Clear();

        if (!HasFights)
            return;

        FightFigures.Add(FigureOf(GameGlyph.Experience, "SessionExperience", fought.Sum(run => run.Experience), hours));
        FightFigures.Add(FigureOf(GameGlyph.Kamas, "SessionKamas", fought.Sum(run => run.Kamas), hours));

        // What the fights left in the bags counts as much as their kamas (D683).
        var worth = fought.Sum(run => run.Items.Sum(pair => WorthOf(pair.Key, pair.Value)));

        if (worth <= 0)
            return;

        FightFigures.Add(FigureOf(GameGlyph.Kamas, "SessionWorth", worth, hours));
        FightFigures.Add(FigureOf(GameGlyph.Kamas, "SessionTotal", fought.Sum(run => run.Kamas) + worth, hours));
    }

    private SessionFigureViewModel FigureOf(GameGlyph glyph, string name, long count, double hours)
    {
        var culture = Localizer.Culture;
        var rate = hours >= 1.0 / 60 ? Localizer.Format("StatisticsRate", Math.Round(count / hours).ToString("N0", culture)) : Localizer["StatisticsNone"];

        return new SessionFigureViewModel(_icons?.Glyph(glyph), Localizer[name], count.ToString("N0", culture), rate);
    }

    private void RebuildCharacters(IReadOnlyList<RunRecord> all)
    {
        _rebuilding = true;

        try
        {
            Characters.Clear();
            Characters.Add(new StatisticsCharacterViewModel(null, Localizer["StatisticsEveryCharacter"], Select) { IsSelected = _character is null });

            foreach (var character in all.GroupBy(run => new CharacterKey(run.AccountId, run.CharacterId)).OrderBy(group => group.First().CharacterName, StringComparer.Create(Localizer.Culture, true)))
                Characters.Add(new StatisticsCharacterViewModel(character.Key, character.First().CharacterName, Select) { IsSelected = _character == character.Key });

            SelectedCharacter = Characters.FirstOrDefault(character => character.IsSelected);
        }
        finally
        {
            _rebuilding = false;
        }
    }

    private bool IsIn(RunRecord run, DateTimeOffset now)
    {
        var began = run.StartedAt.ToOffset(now.Offset);

        return Period switch
        {
            StatisticsPeriod.Today => began.Date == now.Date,
            StatisticsPeriod.Week => now - began <= TimeSpan.FromDays(7),
            _ => true,
        };
    }

    private StatisticsRunViewModel RunOf(RunRecord run, DateTimeOffset now, IReadOnlyList<RunRecord> all)
    {
        var culture = Localizer.Culture;
        var began = run.StartedAt.ToOffset(now.Offset);
        var from = began.Date == now.Date ? began.ToString("t", culture) : began.ToString("g", culture);
        var isLive = run.Outcome is null;
        var isFailed = run.Outcome is ActivityOutcome.Failed;
        var span = isLive || run.EndedAt is not { } ended
            ? Localizer.Format("StatisticsSince", from)
            : Localizer.Format("StatisticsSpan", from, ended.ToOffset(now.Offset).ToString("t", culture));

        // A run stopped or done ended as runs do, and its figures say its length: only one going on, or failed, says so.
        var end = isLive ? Localizer["StatisticsOngoing"] : isFailed ? Localizer["ActivityFailed"] : "";
        var key = new CharacterKey(run.AccountId, run.CharacterId);
        var known = _accounts?.Find(key);
        var head = known?.BreedId is { } breed ? _icons?.Head(breed, known.IsFemale ?? false) : null;

        var (worth, change, isBetter, best) = BalanceOf(run, all);

        var reasons = run.Reasons.Select(reason => _says?.Say(reason.In(culture)) ?? "").Where(said => said.Length > 0).ToList();

        return new StatisticsRunViewModel(TitleOf(run), run.CharacterName, span, end, isLive, isFailed, AvatarInitials.Of(run.CharacterName), BreedColors.Of(known?.BreedId), head, worth, change, isBetter, best)
        {
            Key = key,
            Figures = DurationText(DurationOf(run)) + FightsOf(run.FightsWon, run.FightsLost),
            Reason = isLive || reasons.Count is 0 ? "" : reasons[0],
            Reasons = string.Join("\n", reasons),
        };
    }

    private string DurationText(TimeSpan duration)
    {
        if (duration < TimeSpan.FromMinutes(1))
            return Localizer.Format("ElapsedSeconds", (int)duration.TotalSeconds);

        return duration < TimeSpan.FromHours(1)
            ? Localizer.Format("ElapsedMinutes", (int)duration.TotalMinutes)
            : Localizer.Format("ElapsedHours", (int)duration.TotalHours, duration.Minutes);
    }

    private void Select(StatisticsCharacterViewModel character)
    {
        _character = character.Key;
        _changed = true;
        Refresh(null);
    }

    private void Show(StatisticsPeriod period)
    {
        Period = period;
        _changed = true;
        Refresh(null);
    }

    partial void OnSelectedCharacterChanged(StatisticsCharacterViewModel? value)
    {
        if (!_rebuilding && value is not null && value.Key != _character)
            Select(value);
    }

    [RelayCommand]
    private void ShowToday()
    {
        Show(StatisticsPeriod.Today);
    }

    [RelayCommand]
    private void ShowWeek()
    {
        Show(StatisticsPeriod.Week);
    }

    [RelayCommand]
    private void ShowAll()
    {
        Show(StatisticsPeriod.All);
    }
}
