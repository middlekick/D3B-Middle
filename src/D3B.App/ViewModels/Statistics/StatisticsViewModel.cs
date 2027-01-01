using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.App.Controls.Tables;
using D3B.App.Hosting;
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
using D3B.Storage.Events;
using D3B.Storage.Ledgers;
using D3B.Storage.Runs;
using D3B.Storage.Stocks;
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

    // The runs listed: the figures count them all, and nobody reads a year of them.
    private const int MostRuns = 100;
    private const int WeekDays = 7;
    private const int MonthDays = 30;
    private const double DayHeight = 90;

    private static readonly PriceBook _noPrices = new();

    // A session shorter than that tells little of its profile.
    private static readonly TimeSpan _telling = TimeSpan.FromMinutes(30);

    private RunBook? _book;
    private OperationBook? _operations;
    private List<Part> _parts = [];
    private GameTextFormatter? _says;
    private GameIcons? _icons;
    private AccountBook? _accounts;
    private PriceBook? _prices;
    private int? _priced;
    private TimeProvider _time = TimeProvider.System;
    private (int Runs, int? Operations) _version = (-1, null);
    private CultureInfo? _culture;
    private CharacterKey? _character;
    private bool _changed = true;
    private bool _rebuilding;
    private (int Version, int? Operations, int? Prices, int? Events, DateTime Day, CultureInfo Culture)? _latestRead;
    private EventBook? _events;
    private WealthBook? _wealth;
    private IServiceProvider? _services;
    private readonly Dictionary<int, SessionPickViewModel> _picks = [];
    private readonly List<int> _compared = [];

    /// <summary>Gets the app's texts.</summary>
    public Localizer Localizer { get; }

    /// <summary>Gets what moved the kamas over the period (D741).</summary>
    public LedgerViewModel Ledger { get; }

    /// <summary>Gets the charts of the period, beside the days before (D784).</summary>
    public GrowthViewModel Growth { get; }

    /// <summary>Gets the defeats, and what may explain them (D804).</summary>
    public DefeatsViewModel Defeats { get; }

    /// <summary>Gets the filters beside the character and the period (D743).</summary>
    public IReadOnlyList<StatisticsFilterViewModel> Filters { get; }

    /// <summary>Gets every character the runs name, every one first.</summary>
    public ObservableCollection<StatisticsCharacterViewModel> Characters { get; } = [];

    /// <summary>Gets the resources the runs counted brought, the most first.</summary>
    public ObservableCollection<StatisticsResourceViewModel> Resources { get; } = [];

    /// <summary>Gets the experience and kamas the runs' fights gave, and by hour of the runs that fought (D505).</summary>
    public ObservableCollection<SessionFigureViewModel> FightFigures { get; } = [];

    /// <summary>Gets the figures at the top: the kamas received, the loot's worth, those of an hour, the time and the fights (D687, D740).</summary>
    [ObservableProperty]
    public partial IReadOnlyList<StatisticsTileViewModel> Tiles { get; private set; } = [];

    /// <summary>Gets what the figures leave out or estimate, said plainly; empty when nothing (D740).</summary>
    [ObservableProperty]
    public partial string Notes { get; private set; } = "";

    /// <summary>Gets how many runs the period holds, those listed among them.</summary>
    [ObservableProperty]
    public partial string RunCount { get; private set; } = "";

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

    /// <summary>Gets what was played, by profile or activity, the last first: the home page's (D762).</summary>
    public IReadOnlyList<string> LastTitles { get; private set; } = [];

    /// <summary>Gets what the day brought, every character's: the home page's (D761).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasToday))]
    public partial IReadOnlyList<StatisticsTileViewModel> Today { get; private set; } = [];

    /// <summary>Gets whether something was played today.</summary>
    public bool HasToday => Today.Count > 0;

    /// <summary>Gets each character's last session, or the one it runs (D675).</summary>
    public IReadOnlyDictionary<CharacterKey, StatisticsRunViewModel> LastOf { get; private set; } = new Dictionary<CharacterKey, StatisticsRunViewModel>();

    /// <summary>Gets the period the page counts the runs of.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsToday), nameof(IsWeek), nameof(IsAll), nameof(IsYesterday), nameof(IsDays30), nameof(IsMonth), nameof(IsChosen), nameof(ShowsAllRuns))]
    public partial StatisticsPeriod Period { get; private set; } = StatisticsPeriod.Today;

    /// <summary>Gets whether the ledger shows, else the sessions (D741).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsSessions), nameof(ShowsNoSession), nameof(IsSessions))]
    public partial bool IsLedger { get; private set; }

    /// <summary>Gets a value indicating whether the charts show, in place of the sessions.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsSessions), nameof(ShowsNoSession), nameof(IsSessions))]
    public partial bool IsGrowth { get; private set; }

    /// <summary>Gets a value indicating whether the defeats show, in place of the sessions (D804).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsSessions), nameof(ShowsNoSession), nameof(IsSessions))]
    public partial bool IsDefeats { get; private set; }

    /// <summary>Gets a value indicating whether the sessions are what is looked at.</summary>
    public bool IsSessions => !IsLedger && !IsGrowth && !IsDefeats;

    /// <summary>Gets what the period's time went to, the longest first (D778).</summary>
    [ObservableProperty]
    public partial IReadOnlyList<StatisticsProfileViewModel> Phases { get; private set; } = [];

    /// <summary>Gets the two sessions put side by side, or <see langword="null"/> until two are (D783).</summary>
    [ObservableProperty]
    public partial SessionComparisonViewModel? Comparison { get; private set; }

    /// <summary>Gets a value indicating whether one session waits for another to be compared with.</summary>
    [ObservableProperty]
    public partial bool IsComparing { get; private set; }

    /// <summary>Gets or sets the first day of the days chosen (D743).</summary>
    [ObservableProperty]
    public partial DateTime? FirstDay { get; set; }

    /// <summary>Gets or sets the last of them.</summary>
    [ObservableProperty]
    public partial DateTime? LastDay { get; set; }

    /// <summary>Gets the filters' button: how many are on, or the period when no other button shows it.</summary>
    [ObservableProperty]
    public partial string FiltersText { get; private set; } = "";

    /// <summary>Gets or sets what became of the last export.</summary>
    [ObservableProperty]
    public partial string ExportText { get; set; } = "";

    /// <summary>Gets whether a filter is on.</summary>
    [ObservableProperty]
    public partial bool IsFiltered { get; private set; }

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
    [NotifyPropertyChangedFor(nameof(ShowsSessions), nameof(ShowsNoSession))]
    public partial bool IsAvailable { get; private set; }

    /// <summary>Gets whether no run is counted.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsAllRuns), nameof(ShowsSessions), nameof(ShowsNoSession))]
    public partial bool IsEmpty { get; private set; } = true;

    /// <summary>Gets whether the period has days to compare.</summary>
    public bool HasDays => Days.Count > 0;

    /// <summary>Gets whether the sessions show, the period having some.</summary>
    public bool ShowsSessions => IsAvailable && IsSessions && !IsEmpty;

    /// <summary>Gets whether the sessions would show, the period having none.</summary>
    public bool ShowsNoSession => IsAvailable && IsSessions && IsEmpty;

    /// <summary>Gets whether the page counts yesterday.</summary>
    public bool IsYesterday => Period is StatisticsPeriod.Yesterday;

    /// <summary>Gets whether the page counts the last 30 days.</summary>
    public bool IsDays30 => Period is StatisticsPeriod.Days30;

    /// <summary>Gets whether the page counts the month under way.</summary>
    public bool IsMonth => Period is StatisticsPeriod.Month;

    /// <summary>Gets whether the page counts the days chosen.</summary>
    public bool IsChosen => Period is StatisticsPeriod.Chosen;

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

    /// <summary>Gets the columns of what was brought back (D819).</summary>
    public TableLayout Columns { get; }

    /// <summary>Initializes a new instance of the <see cref="StatisticsViewModel"/> class.</summary>
    /// <param name="localizer">The app's texts.</param>
    /// <param name="preferences">What the app remembers, or <see langword="null"/> to remember nothing.</param>
    public StatisticsViewModel(Localizer localizer, AppPreferences? preferences = null)
    {
        Columns = new TableLayout(
            "Statistics",
            preferences,
            new TableColumn("Icon", "", 22),
            new TableColumn("Name", "ColumnItem", 1) { Stretches = true },
            new TableColumn("Share", "ColumnShare", 50) { Sorts = false },
            new TableColumn("Worth", "ColumnWorth", 125),
            new TableColumn("Count", "ColumnCount", 66),
            new TableColumn("Rate", "ColumnRate", 56),
            new TableColumn("Menu", "", 20) { HoldsMenu = true })
        { Sorted = () => Rebuild(_book?.Runs ?? []) };
        Localizer = localizer;
        Ledger = new LedgerViewModel(localizer);
        Defeats = new DefeatsViewModel(localizer);
        Growth = new GrowthViewModel(localizer);
        Filters =
        [
            new StatisticsFilterViewModel("FilterServer", run => run.ServerId is { } server ? [Key(server)] : [], Recount),
            new StatisticsFilterViewModel("FilterTeam", run => run.LeaderId is { } leader ? [Key(leader)] : [], Recount),
            new StatisticsFilterViewModel("FilterProfile", run => [TitleOf(run)], Recount),
            new StatisticsFilterViewModel("FilterActivity", run => [run.Activity], Recount),
            new StatisticsFilterViewModel("FilterZone", run => run.SubAreaId is { } zone ? [Key(zone)] : [], Recount),
            new StatisticsFilterViewModel("FilterJob", run => run.Jobs.Select(job => Key(job.JobId)), Recount),
            new StatisticsFilterViewModel("FilterResource", run => run.Items.Keys.Select(item => Key(item)), Recount),
        ];
    }

    /// <summary>Reads the runs again, in the language chosen.</summary>
    /// <param name="services">The host's services, once it runs.</param>
    public void Refresh(IServiceProvider? services)
    {
        Attach(services);
        Defeats.Refresh(services);

        if (_book is null || (!_changed && (_book.Version, _operations?.Version) == _version && _prices?.Version == _priced && Localizer.Culture.Equals(_culture)))
            return;

        _version = (_book.Version, _operations?.Version);
        _priced = _prices?.Version;
        _culture = Localizer.Culture;
        _changed = false;
        Rebuild(_book.Runs);
    }

    /// <summary>Reads the last sessions again, whichever tab shows: the home page's (D675).</summary>
    /// <param name="services">The host's services, once it runs.</param>
    public void RefreshLatest(IServiceProvider? services)
    {
        Attach(services);

        if (_book is null)
            return;

        var now = _time.GetLocalNow();
        var asked = (_book.Version, _operations?.Version, _prices?.Version, _events?.Version, now.Date, Localizer.Culture);

        if (asked == _latestRead)
            return;

        _latestRead = asked;

        var runs = _book.Runs;

        Today = TilesOf(DateOnly.FromDateTime(now.Date));
        LastTitles = [.. runs.Select(TitleOf).Distinct(StringComparer.Ordinal)];

        Latest = [.. runs.Take(LatestCount).Select(run => RunOf(run, now, runs))];
        LastOf = runs.DistinctBy(run => new CharacterKey(run.AccountId, run.CharacterId)).ToDictionary(run => new CharacterKey(run.AccountId, run.CharacterId), run => RunOf(run, now, runs));
    }

    private void Attach(IServiceProvider? services)
    {
        if (services is not null && _book is null)
        {
            _services = services;
            _wealth = services.GetService<WealthBook>();
            _book = services.GetService<RunBook>();
            _operations = services.GetService<OperationBook>();
            _time = services.GetService<TimeProvider>() ?? TimeProvider.System;
            _says = new GameTextFormatter(Localizer, services.GetService<GameWorld>(), services.GetService<GameTexts>(), services.GetService<GameTables>());
            _icons = GameIcons.Of(services.GetService<GameTables>());
            _accounts = services.GetService<AccountBook>();
            _events = services.GetService<EventBook>();
            _prices = services.GetService<PriceBook>();
            IsAvailable = _book is not null;
        }
    }

    private static string Key(long id)
    {
        return id.ToString(CultureInfo.InvariantCulture);
    }

    private static int Id(string key)
    {
        return int.Parse(key, CultureInfo.InvariantCulture);
    }

    private static DateOnly? Day(DateTime? day)
    {
        return day is { } chosen ? DateOnly.FromDateTime(chosen) : null;
    }

    private static string TitleOf(RunRecord run)
    {
        return run.Title is { Length: > 0 } named ? named : run.Activity;
    }

    private static double? PerHour(long kamas, TimeSpan time)
    {
        return time >= TimeSpan.FromMinutes(1) ? Math.Round(kamas / time.TotalHours) : null;
    }

    private void Rebuild(IReadOnlyList<RunRecord> all)
    {
        RebuildCharacters(all);

        var now = _time.GetLocalNow();
        var today = DateOnly.FromDateTime(now.Date);
        var culture = Localizer.Culture;
        var (firstDay, lastDay) = Period switch
        {
            StatisticsPeriod.Today => (today, today),
            StatisticsPeriod.Yesterday => (today.AddDays(-1), today.AddDays(-1)),
            StatisticsPeriod.Week => (today.AddDays(1 - WeekDays), today),
            StatisticsPeriod.Days30 => (today.AddDays(1 - MonthDays), today),
            StatisticsPeriod.Month => (new DateOnly(today.Year, today.Month, 1), today),
            StatisticsPeriod.Chosen => (Day(FirstDay) ?? DateOnly.MinValue, Day(LastDay) ?? today),
            _ => (DateOnly.MinValue, today),
        };
        var from = firstDay == DateOnly.MinValue ? DateTimeOffset.MinValue : MidnightOf(firstDay);
        var to = lastDay >= today ? DateTimeOffset.MaxValue : MidnightOf(lastDay.AddDays(1));
        var own = all.Where(run => (_character is not { } key || (run.AccountId == key.AccountId && run.CharacterId == key.CharacterId)) && Filters.All(filter => filter.Keeps(run))).ToList();
        var parts = own.Select(run => RunSlice.Of(run, from, to)).OfType<RunSlice>().Select(Reckoned).ToList();

        _parts = parts;
        RebuildLedger(all, own, from, to);
        RebuildFilters(all);

        var time = RunSlice.RealTime(parts.Select(part => part.Slice));
        var hours = time.TotalHours;
        var total = parts.Sum(part => part.Slice.Brought.Items.Values.Sum());

        IsEmpty = parts.Count is 0;
        ResourcesValue = total.ToString("N0", culture);
        TimeValue = DurationText(time);
        RateValue = hours >= 1.0 / 60 ? Localizer.Format("StatisticsRate", Math.Round(total / hours).ToString("N0", culture)) : Localizer["StatisticsNone"];

        var jobs = JobsOf(parts);

        var levels = jobs.Sum(job => job.To - job.From);

        Summary = string.Join(" · ", ResourcesValue, TimeValue, RateValue);
        LevelsValue = Localizer.Format(levels == 1 ? "StatisticsLevelsOne" : "StatisticsLevels", levels);
        LevelsDetail = SaidOf(jobs);

        Resources.Clear();

        // Each run's items at that run's prices: what a session was worth does not move with the market (D737).
        var counts = parts
            .SelectMany(part => part.Slice.Brought.Items.Select(pair => (Item: pair.Key, Count: pair.Value, Worth: pair.Value * part.Worth.Prices.GetValueOrDefault(pair.Key))))
            .GroupBy(brought => brought.Item)
            .Select(group => (Item: group.Key, Count: group.Sum(brought => brought.Count), Worth: group.Sum(brought => brought.Worth)))
            .OrderByDescending(brought => brought.Worth).ThenByDescending(brought => brought.Count).ThenBy(brought => brought.Item)
            .ToList();
        var most = counts.Count > 0 ? counts.Max(brought => brought.Count) : 0;
        var dearest = counts.Count > 0 ? counts[0].Worth : 0;

        foreach (var (item, count, worth) in Columns.Order(counts, (brought, column) => column switch
        {
            "Name" => _says?.Item(brought.Item) ?? "",
            "Worth" => brought.Worth,
            _ => brought.Count,
        }))
        {
            var rate = hours >= 1.0 / 60 ? Localizer.Format("StatisticsRate", Math.Round(count / hours).ToString("N0", culture)) : null;

            Resources.Add(new StatisticsResourceViewModel(_icons?.Item(item), _says?.Item(item) ?? item.ToString(culture), count.ToString("N0", culture), rate, dearest > 0 ? 100.0 * worth / dearest : most > 0 ? 100.0 * count / most : 0, worth > 0 ? Localizer.Format("PricesKamas", worth.ToString("N0", culture)) : Localizer["StatisticsNoPrice"]));
        }

        Phases =
        [
            .. PhaseText.Shares(parts.Select(part => part.Slice.Run)).Select(phase => new StatisticsProfileViewModel(Localizer[$"Phase{phase.Phase}"], phase.Share.ToString("P0", culture), DurationText(phase.Time), 100 * phase.Share)),
        ];
        RebuildGrowth(own, firstDay, lastDay);
        Defeats.Show(_character, from, to);
        Compare();
        RebuildFights(parts);
        RebuildOverview(parts, own, Period is StatisticsPeriod.Today or StatisticsPeriod.Yesterday ? null : (firstDay, lastDay), from, time);
        Runs.Clear();
        RunCount = parts.Count > MostRuns ? Localizer.Format("StatisticsRunsListed", MostRuns, parts.Count.ToString("N0", culture)) : parts.Count.ToString("N0", culture);

        foreach (var part in parts.Take(MostRuns))
            Runs.Add(RunOf(part.Slice.Run, now, all));
    }

    // No note says when a level came: it counts where the run ends.
    private static List<(int JobId, int From, int To)> JobsOf(List<Part> parts)
    {
        return [.. parts.Where(part => part.Slice.To == part.Slice.Run.StoppedAt).SelectMany(part => part.Slice.Run.Jobs).GroupBy(job => job.JobId).Select(job => (JobId: job.Key, From: job.Min(gained => gained.FromLevel), To: job.Max(gained => gained.ToLevel))).Where(job => job.To > job.From)];
    }

    private string SaidOf(List<(int JobId, int From, int To)> jobs)
    {
        return string.Join(", ", jobs.Select(job => Localizer.Format("StatisticsLevelsOf", _says?.Name(GameTextValue.Job(job.JobId)) ?? job.JobId.ToString(Localizer.Culture), job.From, job.To)));
    }

    /// <summary>Gives what a day brought and cost, as the home page says today's (D797).</summary>
    /// <param name="day">The day.</param>
    /// <returns>The tiles; none when nothing happened.</returns>
    public IReadOnlyList<StatisticsTileViewModel> TilesOf(DateOnly day)
    {
        if (_book is null)
            return [];

        var culture = Localizer.Culture;
        var (from, to) = (MidnightOf(day), MidnightOf(day.AddDays(1)));
        var parts = _book.Runs.Select(run => RunSlice.Of(run, from, to)).OfType<RunSlice>().Select(Reckoned).ToList();
        var moved = (_operations?.Operations ?? []).Where(operation => operation.At >= from && operation.At < to && LedgerViewModel.Counts(operation.Nature)).ToList();
        var levels = (_events?.Events ?? []).Count(one => one.Kind is EventKind.LevelUp && one.At >= from && one.At < to);

        if (parts.Count is 0 && moved.Count is 0 && levels is 0)
            return [];

        // Before the ledger's first word, the fights' kamas alone are known.
        var received = _operations?.Operations is { Count: > 0 } ? moved.Where(operation => operation.Amount > 0).Sum(operation => operation.Amount) : parts.Sum(part => part.Slice.Brought.Kamas);
        var spent = -moved.Where(operation => operation.Amount < 0).Sum(operation => operation.Amount);
        var told = parts.Where(part => !part.Slice.Run.IsLootUnknown).ToList();
        var made = told.Sum(part => part.Kamas);
        var time = RunSlice.RealTime(parts.Select(part => part.Slice));
        var (won, lost) = (parts.Sum(part => part.Slice.Brought.Won), parts.Sum(part => part.Slice.Brought.Lost));
        var jobs = JobsOf(parts);

        return
        [
            new StatisticsTileViewModel(Localizer["LedgerResult"], (received - spent).ToString("+#,0;-#,0;0", culture), Localizer.Format("LedgerResultOf", received.ToString("N0", culture), spent.ToString("N0", culture))),
            new StatisticsTileViewModel(Localizer["StatisticsLoot"], parts.Sum(part => part.Loot).ToString("N0", culture), Localizer["HomeLootDetail"]),
            new StatisticsTileViewModel(Localizer["StatisticsPerHour"], PerHour(made, RunSlice.RealTime(told.Select(part => part.Slice)))?.ToString("N0", culture) ?? "–", Localizer.Format("HomeOverTime", DurationText(time))),
            new StatisticsTileViewModel(Localizer["StatisticsFightsWon"], won.ToString("N0", culture), Localizer.Format("HomeFightsLost", lost.ToString("N0", culture))),
            new StatisticsTileViewModel(Localizer["HomeLevels"], (levels + jobs.Sum(job => job.To - job.From)).ToString("N0", culture), jobs.Count > 0 ? SaidOf(jobs) : Localizer["HomeLevelsDetail"]),
        ];
    }

    // The figures at the top, the days and the profiles: the answers looked for first (D687).
    private void RebuildOverview(List<Part> parts, List<RunRecord> own, (DateOnly First, DateOnly Last)? days, DateTimeOffset from, TimeSpan time)
    {
        var culture = Localizer.Culture;
        var (won, lost) = (parts.Sum(part => part.Slice.Brought.Won), parts.Sum(part => part.Slice.Brought.Lost));
        var added = RunSlice.AddedTime(parts.Select(part => part.Slice));
        var unpriced = parts.SelectMany(part => part.Worth.Unpriced(part.Slice.Brought.Items)).Distinct().Count();
        var players = parts.DistinctBy(part => (part.Slice.Run.AccountId, part.Slice.Run.CharacterId)).Count();

        // A run whose loot went unrecorded would make its hours look poor (D740).
        var told = parts.Where(part => !part.Slice.Run.IsLootUnknown).ToList();
        var made = told.Sum(part => part.Kamas);

        // Before the ledger, the fights' kamas alone are known: none of a period says what was spent.
        var opened = _operations?.Operations is { Count: > 0 } kept ? kept[^1].At : (DateTimeOffset?)null;
        var isTold = !Ledger.IsEmpty;
        var perCharacter = players > 1 && PerHour(made, RunSlice.AddedTime(told.Select(part => part.Slice))) is { } each ? Localizer.Format("StatisticsPerCharacter", each.ToString("N0", culture)) : "";

        Tiles =
        [
            isTold
                ? new StatisticsTileViewModel(Localizer["LedgerResult"], (Ledger.Received - Ledger.Spent).ToString("+#,0;-#,0;0", culture), Localizer.Format("LedgerResultOf", Ledger.Received.ToString("N0", culture), Ledger.Spent.ToString("N0", culture)))
                : new StatisticsTileViewModel(Localizer["StatisticsReceived"], parts.Sum(part => part.Slice.Brought.Kamas).ToString("N0", culture), Localizer["StatisticsReceivedDetail"]),
            new StatisticsTileViewModel(Localizer["StatisticsLoot"], parts.Sum(part => part.Loot).ToString("N0", culture), unpriced > 0 ? Localizer.Plural("StatisticsUnpriced", unpriced) : Localizer["StatisticsLootDetail"]),
            new StatisticsTileViewModel(Localizer["StatisticsPerHour"], PerHour(made, RunSlice.RealTime(told.Select(part => part.Slice)))?.ToString("N0", culture) ?? "–", string.Join(" · ", new[] { Localizer.Format("StatisticsPerHourDetail", made.ToString("N0", culture)), perCharacter }.Where(said => said.Length > 0))),
            new StatisticsTileViewModel(Localizer["StatisticsTime"], TimeValue, added - time >= TimeSpan.FromMinutes(1) ? Localizer.Format("StatisticsAddedTime", DurationText(added), Localizer.Plural("StatisticsSessionCount", parts.Count)) : Localizer.Plural("StatisticsSessionCount", parts.Count)),
            new StatisticsTileViewModel(Localizer["StatisticsFightsWon"], won.ToString("N0", culture), won + lost > 0 ? Localizer.Format("StatisticsFightsDetail", (won / (double)(won + lost)).ToString("P0", culture), lost.ToString("N0", culture), parts.Sum(part => part.Slice.Brought.Deaths).ToString("N0", culture)) : ""),
        ];

        Notes = string.Join(" · ", new[]
        {
            isTold && opened is { } since && since > from && parts.Exists(part => part.Slice.From < since) ? Localizer.Format("LedgerSince", Local(since).ToString("g", culture)) : "",
            Noted("StatisticsLootUnknown", parts.Count - told.Count),
            Noted("StatisticsShared", parts.Count(part => part.Slice.IsEstimated)),
            Noted("StatisticsRebuilt", parts.Count(part => part.Worth.Origin is WorthOrigin.Rebuilt)),
            Noted("StatisticsAtToday", parts.Count(part => part.Worth.Origin is WorthOrigin.Today)),
            Noted("StatisticsNoServer", parts.Count(part => part.Worth.Origin is WorthOrigin.UnknownServer)),
        }.Where(note => note.Length > 0));

        var profiles = parts.GroupBy(part => TitleOf(part.Slice.Run))
            .Select(group => (Name: group.Key, Parts: group.ToList(), Told: group.Where(part => !part.Slice.Run.IsLootUnknown).ToList()))
            .Select(group => (group.Name, group.Parts, Rate: PerHour(group.Told.Sum(part => part.Kamas), RunSlice.AddedTime(group.Told.Select(part => part.Slice))) ?? 0))
            .OrderByDescending(group => group.Rate)
            .ToList();
        var best = Math.Max(1, profiles.Count > 0 ? profiles[0].Rate : 0);

        Profiles = [.. profiles.Select(group => new StatisticsProfileViewModel(group.Name, group.Rate > 0 ? Localizer.Format("PricesPerHour", group.Rate.ToString("N0", culture)) : "–", $"{Localizer.Plural("StatisticsSessionCount", group.Parts.Count)} · {DurationText(RunSlice.AddedTime(group.Parts.Select(part => part.Slice)))}{FightsOf(group.Parts.Sum(part => part.Slice.Brought.Won), group.Parts.Sum(part => part.Slice.Brought.Lost))}", Math.Max(0, 100 * group.Rate / best)))];

        if (days is not { } period || parts.Count is 0)
        {
            Days = [];

            return;
        }

        // No more bars than the chart holds: the last ones.
        var count = Math.Min(IsAll ? DayCount : MonthDays + 1, period.Last.DayNumber - period.First.DayNumber + 1);
        var first = Enumerable.Range(0, count).Select(back => period.Last.AddDays(-back)).Reverse().ToList();
        var held = first.ConvertAll(day => own.Select(run => RunSlice.Of(run, MidnightOf(day), MidnightOf(day.AddDays(1)))).OfType<RunSlice>().Select(Reckoned).ToList());
        var worths = held.ConvertAll(day => day.Sum(part => part.Kamas));
        var most = Math.Max(1, worths.Max());

        Days = [.. first.Select((day, index) => new StatisticsDayViewModel(day.ToString(count <= WeekDays ? "ddd d" : "%d", culture), worths[index] > 0 ? Math.Max(2, DayHeight * worths[index] / most) : 0, $"{day.ToString("D", culture)}\n{Localizer.Format("PricesKamas", worths[index].ToString("N0", culture))} · {DurationText(RunSlice.RealTime(held[index].Select(part => part.Slice)))}{(held[index].Exists(part => part.Slice.IsEstimated) ? " · " + Localizer["StatisticsEstimated"] : "")}"))];

        string Noted(string key, int count)
        {
            return count > 0 ? Localizer.Plural(key, count) : "";
        }
    }

    // A day begins at the clock's midnight: the summer's and the winter's are not as many hours apart.
    private DateTimeOffset MidnightOf(DateOnly day)
    {
        var midnight = day.ToDateTime(TimeOnly.MinValue);

        return new DateTimeOffset(midnight, _time.LocalTimeZone.GetUtcOffset(midnight));
    }

    private DateTimeOffset Local(DateTimeOffset at)
    {
        return TimeZoneInfo.ConvertTime(at, _time.LocalTimeZone);
    }

    private Part Reckoned(RunSlice slice)
    {
        var worth = RunWorth.Of(slice.Run, _prices);

        return new Part(slice, worth, worth.Of(slice.Brought.Items));
    }

    private string FightsOf(int won, int lost)
    {
        return won + lost > 0 ? " · " + Localizer.Format("StatisticsRunFights", won, won + lost) : "";
    }

    private string KamasText(long kamas, double? perHour)
    {
        var culture = Localizer.Culture;
        var total = Localizer.Format("PricesKamas", kamas.ToString("N0", culture));

        return perHour is { } rate ? total + " · " + Localizer.Format("PricesPerHour", Math.Round(rate).ToString("N0", culture)) : total;
    }

    // What the session's figures leave out or estimate, said beside them (D740).
    private string NoteOf(RunRecord run, SessionBalance balance)
    {
        return string.Join(" · ", new[]
        {
            balance.IsLootUnknown ? Localizer["StatisticsRunLootUnknown"] : "",
            balance.Unpriced > 0 ? Localizer.Plural("StatisticsUnpriced", balance.Unpriced) : "",
            balance.Origin is WorthOrigin.Kept || run.Items.Count is 0 ? "" : Localizer[$"StatisticsWorth{balance.Origin}"],
        }.Where(note => note.Length > 0));
    }

    private void RebuildFights(List<Part> parts)
    {
        // By hour of the runs that fought: a harvest's hours beside a hunt's would hide what the hunt gives.
        var fought = parts.Where(part => part.Slice.Run.FightsWon + part.Slice.Run.FightsLost > 0).ToList();
        var time = RunSlice.RealTime(fought.Select(part => part.Slice));

        HasFights = fought.Count > 0;
        FightsSummary = Localizer.Format("StatisticsFightsSummary", fought.Sum(part => part.Slice.Brought.Won), fought.Sum(part => part.Slice.Brought.Lost), fought.Sum(part => part.Slice.Brought.Deaths));
        FightFigures.Clear();

        if (!HasFights)
            return;

        FightFigures.Add(FigureOf(GameGlyph.Experience, "SessionExperience", fought.Sum(part => part.Slice.Brought.Experience), time));
        FightFigures.Add(FigureOf(GameGlyph.Kamas, "SessionKamas", fought.Sum(part => part.Slice.Brought.Kamas), time));

        // What the fights left in the bags counts as much as their kamas (D683), over the runs that tell it.
        var told = fought.Where(part => !part.Slice.Run.IsLootUnknown).ToList();
        var worth = told.Sum(part => part.Loot);

        if (worth <= 0)
            return;

        time = RunSlice.RealTime(told.Select(part => part.Slice));
        FightFigures.Add(FigureOf(GameGlyph.Kamas, "SessionWorth", worth, time));
        FightFigures.Add(FigureOf(GameGlyph.Kamas, "SessionTotal", told.Sum(part => part.Kamas), time));
    }

    private SessionFigureViewModel FigureOf(GameGlyph glyph, string name, long count, TimeSpan time)
    {
        var culture = Localizer.Culture;
        var rate = PerHour(count, time) is { } hourly ? Localizer.Format("StatisticsRate", hourly.ToString("N0", culture)) : Localizer["StatisticsNone"];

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

    // Two at most: a third takes the place of the first.
    private SessionPickViewModel PickOf(int run)
    {
        if (!_picks.TryGetValue(run, out var pick))
            _picks[run] = pick = new SessionPickViewModel(run, Pick);

        return pick;
    }

    private void Pick(int run)
    {
        if (!_compared.Remove(run))
            _compared.Add(run);

        if (_compared.Count > 2)
            _compared.RemoveAt(0);

        foreach (var pick in _picks.Values)
            pick.IsOn = _compared.Contains(pick.RunId);

        Compare();
    }

    private void Compare()
    {
        IsComparing = _compared.Count is 1;
        Comparison = _compared.Count is 2 && _book is { } book && book.Runs.FirstOrDefault(run => run.Id == _compared[0]) is { } left && book.Runs.FirstOrDefault(run => run.Id == _compared[1]) is { } right ? Compared(left, right) : null;
    }

    private SessionComparisonViewModel Compared(RunRecord left, RunRecord right)
    {
        var culture = Localizer.Culture;
        var (first, second) = (SessionBalance.Of(left, [], _prices ?? _noPrices), SessionBalance.Of(right, [], _prices ?? _noPrices));
        var settings = new SettingDifferences(Localizer, _services).Of(left.Settings, right.Settings);
        List<ComparisonRowViewModel> rows =
        [
            Both("StatisticsTime", (_, balance) => DurationText(balance.Duration)),
            Both("PricesKamasName", (_, balance) => balance.Kamas.ToString("N0", culture)),
            Both("StatisticsPerHour", (_, balance) => balance.PerHour?.ToString("N0", culture) ?? "–"),
            Both("SessionExperience", (run, balance) => Hourly(run.Experience, balance)),
            Both("ZoneItems", (run, balance) => run.IsLootUnknown ? "–" : Hourly(run.Items.Values.Sum(), balance)),
            Both("ZoneWins", (run, _) => run.FightsWon + run.FightsLost > 0 ? $"{run.FightsWon.ToString("N0", culture)} / {(run.FightsWon + run.FightsLost).ToString("N0", culture)}" : "–"),
            Both("ZoneFight", (run, _) => run.Times.Count > 0 && run.FightsWon + run.FightsLost > 0 ? DurationText(TimeSpan.FromSeconds(run.Times.GetValueOrDefault((int)RunPhase.Fight) / (run.FightsWon + run.FightsLost))) : "–"),
            Both("ZoneTimes", (run, _) => PhaseText.Of(Localizer, [run]) is { Length: > 0 } times ? times : "–"),
        ];

        return new SessionComparisonViewModel(
            NameOf(left),
            NameOf(right),
            rows,
            settings ?? [],
            settings is null ? Localizer["CompareNoSettings"] : settings.Count is 0 ? Localizer["CompareSameSettings"] : "",
            first.Duration < _telling || second.Duration < _telling ? Localizer["CompareShort"] : "");

        ComparisonRowViewModel Both(string name, Func<RunRecord, SessionBalance, string> said)
        {
            return new ComparisonRowViewModel(Localizer[name], said(left, first), said(right, second));
        }

        string Hourly(long count, SessionBalance balance)
        {
            return PerHour(count, balance.Duration) is { } rate ? Localizer.Format("ZonePerHour", rate.ToString("N0", culture)) : "–";
        }

        string NameOf(RunRecord run)
        {
            return $"{TitleOf(run)}{(left.CharacterId == right.CharacterId ? "" : " · " + run.CharacterName)} · {Local(run.StartedAt).ToString("g", culture)}";
        }
    }

    // Each figure's days, whatever the period: the charts take theirs, and as many before.
    private void RebuildGrowth(List<RunRecord> own, DateOnly firstDay, DateOnly lastDay)
    {
        if (!IsGrowth)
            return;

        var days = Enum.GetValues<GrowthKind>().ToDictionary(kind => kind, _ => new Dictionary<DateOnly, double>());

        foreach (var run in own)
        {
            var (began, ended) = (DayOf(run.StartedAt), DayOf(run.StoppedAt));

            for (var day = began; day <= ended; day = day.AddDays(1))
            {
                if (RunSlice.Of(run, MidnightOf(day), MidnightOf(day.AddDays(1))) is not { } slice)
                    continue;

                Add(GrowthKind.Experience, day, slice.Brought.Experience);

                if (!run.IsLootUnknown)
                    Add(GrowthKind.Loot, day, Reckoned(slice).Loot);
            }

            Add(GrowthKind.Jobs, ended, run.Jobs.Sum(job => job.Experience));
        }

        foreach (var operation in OperationsOf(own).Where(operation => LedgerViewModel.Counts(operation.Nature)))
            Add(operation.Amount > 0 ? GrowthKind.Received : GrowthKind.Spent, DayOf(operation.At), Math.Abs(operation.Amount));

        foreach (var day in (_wealth?.Days ?? []).Where(day => Filters[0].Key is not { } server || Key(day.ServerId) == server))
            Add(GrowthKind.Wealth, day.Day, day.Total);

        var first = firstDay > DateOnly.MinValue ? firstDay : days.Values.SelectMany(kind => kind.Keys).DefaultIfEmpty(lastDay).Min();

        Growth.Show(days.ToDictionary(kind => kind.Key, IReadOnlyDictionary<DateOnly, double> (kind) => kind.Value), first, lastDay, firstDay > DateOnly.MinValue);

        void Add(GrowthKind kind, DateOnly day, double value)
        {
            days[kind][day] = days[kind].GetValueOrDefault(day) + value;
        }
    }

    private DateOnly DayOf(DateTimeOffset at)
    {
        return DateOnly.FromDateTime(Local(at).Date);
    }

    private StatisticsRunViewModel RunOf(RunRecord run, DateTimeOffset now, IReadOnlyList<RunRecord> all)
    {
        var culture = Localizer.Culture;
        var began = Local(run.StartedAt);
        var from = began.Date == now.Date ? began.ToString("t", culture) : began.ToString("g", culture);
        var isLive = run.Outcome is null;
        var isFailed = run.Outcome is ActivityOutcome.Failed;
        var span = isLive || run.EndedAt is not { } ended
            ? Localizer.Format("StatisticsSince", from)
            : Localizer.Format("StatisticsSpan", from, Local(ended).ToString("t", culture));

        // A run stopped or done ended as runs do, and its figures say its length: only one going on, or failed, says so.
        var end = isLive ? Localizer["StatisticsOngoing"] : isFailed ? Localizer["ActivityFailed"] : "";
        var key = new CharacterKey(run.AccountId, run.CharacterId);
        var known = _accounts?.Find(key);
        var head = known?.BreedId is { } breed ? _icons?.Head(breed, known.IsFemale ?? false) : null;

        // The kamas, those of an hour, and how they moved since the last session alike (D656); beside, what it would be worth now.
        var balance = SessionBalance.Of(run, all, _prices ?? _noPrices);
        var hasKamas = balance.Kamas is not 0;
        var hasMoved = !isLive && balance.Origin is WorthOrigin.Kept or WorthOrigin.Rebuilt && Math.Abs(balance.Now - balance.Kamas) * 100 >= balance.Kamas;

        var reasons = run.Reasons.Select(reason => _says?.Say(reason.In(culture)) ?? "").Where(said => said.Length > 0).ToList();

        return new StatisticsRunViewModel(TitleOf(run), run.CharacterName, span, end, isLive, isFailed, AvatarInitials.Of(run.CharacterName), BreedColors.Of(known?.BreedId), head,
            hasKamas ? KamasText(balance.Kamas, balance.PerHour) : "",
            hasKamas && balance.Change is { } change ? Localizer.Format("StatisticsChange", change.ToString("+0%;-0%;0%", culture)) : "",
            balance.Change >= 0,
            hasKamas ? string.Join("\n", balance.Best.Select(best => $"{_says?.Item(best.ItemId) ?? best.ItemId.ToString(culture)} : {Localizer.Format("PricesKamas", best.Worth.ToString("N0", culture))}")) : "")
        {
            Now = hasKamas && hasMoved ? Localizer.Format("StatisticsNow", balance.Now.ToString("N0", culture)) : "",
            Note = NoteOf(run, balance),
            Key = key,
            Pick = PickOf(run.Id),
            Figures = DurationText(balance.Duration) + FightsOf(run.FightsWon, run.FightsLost),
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

    // The runs' own filters keep the operations of those runs; the character and the server, every one of theirs.
    private IEnumerable<KeptOperation> OperationsOf(List<RunRecord> own)
    {
        var server = Filters[0].Key;
        var runs = Filters.Skip(1).Any(filter => filter.Key is not null) ? own.Select(run => run.Id).ToHashSet() : null;

        return (_operations?.Operations ?? []).Where(operation => (_character is not { } key || operation.Character == key)
            && (server is null || Key(operation.ServerId) == server)
            && (runs is null || (operation.RunId is { } run && runs.Contains(run))));
    }

    private void RebuildLedger(IReadOnlyList<RunRecord> all, List<RunRecord> own, DateTimeOffset from, DateTimeOffset to)
    {
        var names = all.GroupBy(run => new CharacterKey(run.AccountId, run.CharacterId)).ToDictionary(group => group.Key, group => group.First().CharacterName);

        Ledger.Show(
            [.. OperationsOf(own).Where(operation => operation.At >= from && operation.At < to)],
            operation => _accounts?.Find(operation.Character)?.Name ?? names.GetValueOrDefault(operation.Character) ?? Key(operation.CharacterId),
            item => _says?.Item(item) ?? Key(item),
            Local);
    }

    private void RebuildFilters(IReadOnlyList<RunRecord> all)
    {
        var on = Filters.Count(filter => filter.Key is not null);
        var period = Period is StatisticsPeriod.Today or StatisticsPeriod.Week or StatisticsPeriod.All ? null : Localizer[$"Statistics{Period}"];

        IsFiltered = on > 0 || period is not null;
        FiltersText = string.Join(" · ", new[] { period, on > 0 ? Localizer.Plural("StatisticsFilters", on) : null }.OfType<string>()) is { Length: > 0 } said ? said : Localizer["StatisticsFilters"];

        foreach (var filter in Filters)
            filter.List(all, Localizer[$"Statistics{filter.NameKey}"], Localizer["StatisticsEverything"], key => NameOf(filter.NameKey, key, all), Localizer.Culture);
    }

    // A run keeps its activity's name for the logs: one the app has no word for shows as it is.
    private string ActivityOf(string name)
    {
        var said = Localizer[$"StatisticsActivity{name.Replace(" ", "", StringComparison.Ordinal)}"];

        return said.StartsWith('[') ? name : said;
    }

    private string NameOf(string filter, string key, IReadOnlyList<RunRecord> all)
    {
        return filter switch
        {
            "FilterServer" => Localizer.Format("StatisticsServer", key),
            "FilterTeam" => Localizer.Format("StatisticsTeamOf", all.FirstOrDefault(run => Key(run.CharacterId) == key)?.CharacterName ?? key),
            "FilterActivity" => ActivityOf(key),
            "FilterZone" => _says?.Name(GameTextValue.SubArea(Id(key))) ?? key,
            "FilterJob" => _says?.Name(GameTextValue.Job(Id(key))) ?? key,
            "FilterResource" => _says?.Item(Id(key)) ?? key,
            _ => key,
        };
    }

    /// <summary>Writes what the page counts for a spreadsheet: the operations while the ledger shows, else the sessions (D745).</summary>
    /// <returns>The file's name and its content.</returns>
    public (string Name, byte[] Content) Export()
    {
        var name = $"d3b-{(IsLedger ? "operations" : "sessions")}-{_time.GetLocalNow():yyyyMMdd-HHmm}.csv";

        return (name, CsvText.Write(IsLedger ? Ledger.Rows() : SessionRows()));
    }

    private IEnumerable<IReadOnlyList<object?>> SessionRows()
    {
        yield return [.. Localizer["StatisticsCsvHeaders"].Split('|')];

        foreach (var (slice, worth, loot) in _parts)
        {
            var (run, brought) = (slice.Run, slice.Brought);

            yield return [run.Id, Local(slice.From), Local(slice.To), Math.Round(slice.Duration.TotalMinutes), run.CharacterName, run.ServerId, TitleOf(run), NameOf("FilterActivity", run.Activity, []), run.SubAreaId is { } zone ? NameOf("FilterZone", Key(zone), []) : null, brought.Won, brought.Lost, brought.Deaths, brought.Experience, brought.Kamas, brought.Aside, run.IsLootUnknown ? null : loot, run.IsLootUnknown ? null : loot + brought.Net, worth.Unpriced(brought.Items).Count(), Localizer[slice.IsEstimated ? "StatisticsEstimated" : "LedgerSeen"]];
        }
    }

    private void Recount()
    {
        _changed = true;
        Refresh(null);
    }

    private void Select(StatisticsCharacterViewModel character)
    {
        _character = character.Key;
        Recount();
    }

    private void Show(StatisticsPeriod period)
    {
        Period = period;
        Recount();
    }

    partial void OnSelectedCharacterChanged(StatisticsCharacterViewModel? value)
    {
        if (!_rebuilding && value is not null && value.Key != _character)
            Select(value);
    }

    // A day chosen is a period chosen.
    partial void OnFirstDayChanged(DateTime? value)
    {
        Show(StatisticsPeriod.Chosen);
    }

    partial void OnLastDayChanged(DateTime? value)
    {
        Show(StatisticsPeriod.Chosen);
    }

    [RelayCommand]
    private void ShowSessions()
    {
        (IsLedger, IsGrowth, IsDefeats) = (false, false, false);
    }

    [RelayCommand]
    private void ShowLedger()
    {
        (IsLedger, IsGrowth, IsDefeats) = (true, false, false);
    }

    [RelayCommand]
    private void ShowGrowth()
    {
        (IsLedger, IsGrowth, IsDefeats) = (false, true, false);
        Recount();
    }

    [RelayCommand]
    private void ShowDefeats()
    {
        (IsLedger, IsGrowth, IsDefeats) = (false, false, true);
    }

    [RelayCommand]
    private void StopComparing()
    {
        foreach (var pick in _picks.Values)
            pick.IsOn = false;

        _compared.Clear();
        Compare();
    }

    [RelayCommand]
    private void ShowYesterday()
    {
        Show(StatisticsPeriod.Yesterday);
    }

    [RelayCommand]
    private void ShowDays30()
    {
        Show(StatisticsPeriod.Days30);
    }

    [RelayCommand]
    private void ShowMonth()
    {
        Show(StatisticsPeriod.Month);
    }

    [RelayCommand]
    private void ClearFilters()
    {
        foreach (var filter in Filters)
            filter.Clear();

        Show(IsFiltered && Period is not (StatisticsPeriod.Today or StatisticsPeriod.Week) ? StatisticsPeriod.All : Period);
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

    // The part of a run the period holds, with its loot's worth.
    private sealed record Part(RunSlice Slice, RunWorth Worth, long Loot)
    {
        public long Kamas => Slice.Brought.Net + Loot;
    }
}
