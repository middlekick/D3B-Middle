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

    // The runs listed: the figures count them all, and nobody reads a year of them.
    private const int MostRuns = 100;
    private const int WeekDays = 7;
    private const double DayHeight = 90;

    private static readonly PriceBook _noPrices = new();

    private RunBook? _book;
    private GameTextFormatter? _says;
    private GameIcons? _icons;
    private AccountBook? _accounts;
    private PriceBook? _prices;
    private int? _priced;
    private TimeProvider _time = TimeProvider.System;
    private int _version = -1;
    private CultureInfo? _culture;
    private CharacterKey? _character;
    private bool _changed = true;
    private bool _rebuilding;
    private (int Version, int? Prices, CultureInfo Culture)? _latestRead;

    /// <summary>Gets the app's texts.</summary>
    public Localizer Localizer { get; }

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

    /// <summary>Gets each character's last session, or the one it runs (D675).</summary>
    public IReadOnlyDictionary<CharacterKey, StatisticsRunViewModel> LastOf { get; private set; } = new Dictionary<CharacterKey, StatisticsRunViewModel>();

    /// <summary>Gets the period the page counts the runs of.</summary>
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
        if (_book is null || (!_changed && _book.Version == _version && _prices?.Version == _priced && Localizer.Culture.Equals(_culture)))
            return;

        _version = _book.Version;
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

        if (_book is null || (_latestRead is { } read && read.Version == _book.Version && read.Prices == _prices?.Version && Localizer.Culture.Equals(read.Culture)))
            return;

        _latestRead = (_book.Version, _prices?.Version, Localizer.Culture);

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
        var from = Period switch
        {
            StatisticsPeriod.Today => MidnightOf(today),
            StatisticsPeriod.Week => MidnightOf(today.AddDays(1 - WeekDays)),
            _ => DateTimeOffset.MinValue,
        };
        var own = all.Where(run => _character is not { } key || (run.AccountId == key.AccountId && run.CharacterId == key.CharacterId)).ToList();
        var parts = own.Select(run => RunSlice.Of(run, from, DateTimeOffset.MaxValue)).OfType<RunSlice>().Select(Reckoned).ToList();
        var time = RunSlice.RealTime(parts.Select(part => part.Slice));
        var hours = time.TotalHours;
        var total = parts.Sum(part => part.Slice.Brought.Items.Values.Sum());

        IsEmpty = parts.Count is 0;
        ResourcesValue = total.ToString("N0", culture);
        TimeValue = DurationText(time);
        RateValue = hours >= 1.0 / 60 ? Localizer.Format("StatisticsRate", Math.Round(total / hours).ToString("N0", culture)) : Localizer["StatisticsNone"];

        // No note says when a level came: it counts where the run ends.
        var jobs = parts.Where(part => part.Slice.To == part.Slice.Run.StoppedAt).SelectMany(part => part.Slice.Run.Jobs).GroupBy(job => job.JobId).Select(job => (JobId: job.Key, From: job.Min(gained => gained.FromLevel), To: job.Max(gained => gained.ToLevel))).Where(job => job.To > job.From).ToList();

        var levels = jobs.Sum(job => job.To - job.From);

        Summary = string.Join(" · ", ResourcesValue, TimeValue, RateValue);
        LevelsValue = Localizer.Format(levels == 1 ? "StatisticsLevelsOne" : "StatisticsLevels", levels);
        LevelsDetail = string.Join(", ", jobs.Select(job => Localizer.Format("StatisticsLevelsOf", _says?.Name(GameTextValue.Job(job.JobId)) ?? job.JobId.ToString(culture), job.From, job.To)));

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

        foreach (var (item, count, worth) in counts)
        {
            var rate = hours >= 1.0 / 60 ? Localizer.Format("StatisticsRate", Math.Round(count / hours).ToString("N0", culture)) : null;

            Resources.Add(new StatisticsResourceViewModel(_icons?.Item(item), _says?.Item(item) ?? item.ToString(culture), count.ToString("N0", culture), rate, dearest > 0 ? 100.0 * worth / dearest : most > 0 ? 100.0 * count / most : 0, worth > 0 ? Localizer.Format("PricesKamas", worth.ToString("N0", culture)) : Localizer["StatisticsNoPrice"]));
        }

        RebuildFights(parts);
        RebuildOverview(parts, own, today, time);
        Runs.Clear();
        RunCount = parts.Count > MostRuns ? Localizer.Format("StatisticsRunsListed", MostRuns, parts.Count.ToString("N0", culture)) : parts.Count.ToString("N0", culture);

        foreach (var part in parts.Take(MostRuns))
            Runs.Add(RunOf(part.Slice.Run, now, all));
    }

    // The figures at the top, the days and the profiles: the answers looked for first (D687).
    private void RebuildOverview(List<Part> parts, List<RunRecord> own, DateOnly today, TimeSpan time)
    {
        var culture = Localizer.Culture;
        var (won, lost) = (parts.Sum(part => part.Slice.Brought.Won), parts.Sum(part => part.Slice.Brought.Lost));
        var added = RunSlice.AddedTime(parts.Select(part => part.Slice));
        var unpriced = parts.SelectMany(part => part.Worth.Unpriced(part.Slice.Brought.Items)).Distinct().Count();
        var players = parts.DistinctBy(part => (part.Slice.Run.AccountId, part.Slice.Run.CharacterId)).Count();

        // A run whose loot went unrecorded would make its hours look poor (D740).
        var told = parts.Where(part => !part.Slice.Run.IsLootUnknown).ToList();
        var made = told.Sum(part => part.Kamas);

        Tiles =
        [
            new StatisticsTileViewModel(Localizer["StatisticsReceived"], parts.Sum(part => part.Slice.Brought.Kamas).ToString("N0", culture), Localizer["StatisticsReceivedDetail"]),
            new StatisticsTileViewModel(Localizer["StatisticsLoot"], parts.Sum(part => part.Loot).ToString("N0", culture), unpriced > 0 ? Localizer.Plural("StatisticsUnpriced", unpriced) : Localizer["StatisticsLootDetail"]),
            new StatisticsTileViewModel(Localizer["StatisticsPerHour"], PerHour(made, RunSlice.RealTime(told.Select(part => part.Slice)))?.ToString("N0", culture) ?? "–", players > 1 && PerHour(made, RunSlice.AddedTime(told.Select(part => part.Slice))) is { } each ? Localizer.Format("StatisticsPerCharacter", each.ToString("N0", culture)) : Localizer["StatisticsPerHourDetail"]),
            new StatisticsTileViewModel(Localizer["StatisticsTime"], TimeValue, added - time >= TimeSpan.FromMinutes(1) ? Localizer.Format("StatisticsAddedTime", DurationText(added), Localizer.Plural("StatisticsSessionCount", parts.Count)) : Localizer.Plural("StatisticsSessionCount", parts.Count)),
            new StatisticsTileViewModel(Localizer["StatisticsFightsWon"], won.ToString("N0", culture), won + lost > 0 ? Localizer.Format("StatisticsFightsDetail", (won / (double)(won + lost)).ToString("P0", culture), lost.ToString("N0", culture), parts.Sum(part => part.Slice.Brought.Deaths).ToString("N0", culture)) : ""),
        ];

        Notes = string.Join(" · ", new[]
        {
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

        if (IsToday || parts.Count is 0)
        {
            Days = [];

            return;
        }

        var first = Enumerable.Range(0, IsWeek ? WeekDays : DayCount).Select(back => today.AddDays(-back)).Reverse().ToList();
        var days = first.ConvertAll(day => own.Select(run => RunSlice.Of(run, MidnightOf(day), MidnightOf(day.AddDays(1)))).OfType<RunSlice>().Select(Reckoned).ToList());
        var worths = days.ConvertAll(day => day.Sum(part => part.Kamas));
        var most = Math.Max(1, worths.Max());

        Days = [.. first.Select((day, index) => new StatisticsDayViewModel(day.ToString(IsWeek ? "ddd d" : "%d", culture), worths[index] > 0 ? Math.Max(2, DayHeight * worths[index] / most) : 0, $"{day.ToString("D", culture)}\n{Localizer.Format("PricesKamas", worths[index].ToString("N0", culture))} · {DurationText(RunSlice.RealTime(days[index].Select(part => part.Slice)))}{(days[index].Exists(part => part.Slice.IsEstimated) ? " · " + Localizer["StatisticsEstimated"] : "")}"))];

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
        var hasKamas = balance.Kamas > 0;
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

    // The part of a run the period holds, with its loot's worth.
    private sealed record Part(RunSlice Slice, RunWorth Worth, long Loot)
    {
        public long Kamas => Slice.Brought.Kamas + Loot;
    }
}
