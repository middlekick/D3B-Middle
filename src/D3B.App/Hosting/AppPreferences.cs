using System.Text.Json;
using D3B.App.ViewModels.Studio;

namespace D3B.App.Hosting;

/// <summary>What the app remembers of its own: its language, the studio's layout, and the host's settings it changed, in a file of its own beside the database (D101, D151, D321).</summary>
/// <remarks>
/// <para>
/// Read before the window shows, while the host, and its database, still get ready: the window opens in the language and
/// the layout it was left in. A file that does not read, or cannot be written, leaves the app on its defaults, the system's
/// language and the default layout, and the host on its own. The studio is dark only (D320): an older file's theme, and its
/// sidebar folded or not, are read no more and dropped at the next write.
/// </para>
/// <para>
/// The host's settings are its configuration's own keys and values, such as <c>Delays:Display</c> in seconds or
/// <c>Network:Captures:Enabled</c>, which <c>D3B.Host</c> reads the same way: the app gives them to the host as it
/// starts, before the host's own configuration and command line, which win over them. Only what the settings page
/// changed is kept; a setting given back its default is forgotten, so that it follows D3B's.
/// </para>
/// </remarks>
internal sealed class AppPreferences
{
    private const string PreviousSuffix = ".previous";
    private const string UnreadableSuffix = ".unreadable";

    private static readonly JsonSerializerOptions _json = new() { WriteIndented = true };

    private readonly SortedDictionary<string, string> _host;

    /// <summary>Gets the file by default: <c>%LOCALAPPDATA%\D3B\app.json</c>.</summary>
    public static string DefaultPath => System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "D3B", "app.json");

    /// <summary>Gets the file.</summary>
    public string Path { get; }

    /// <summary>Gets the language the app was left in, <c>fr</c> or <c>en</c>, if it was changed.</summary>
    public string? Language { get; private set; }

    /// <summary>Gets the studio's layout as it was left, if it was changed.</summary>
    public StudioLayoutState? Layout { get; private set; }

    /// <summary>Gets the editor's tabs and the bottom panel's, as the app was left (D542).</summary>
    public StudioTabsState? Tabs { get; private set; }

    /// <summary>Gets the assets' folders folded, relative to the project's, as the tree was left (D358).</summary>
    public IReadOnlyList<string> FoldedAssets { get; private set; } = [];

    /// <summary>Gets whether the player has read that the game sessions are recorded on this machine (D409).</summary>
    public bool CapturesNoticeSeen { get; private set; }

    /// <summary>Gets whether the Library shows the project in its folders rather than by kind (D515).</summary>
    public bool LibraryByFolder { get; private set; }

    /// <summary>Gets the most monsters a group attacked for the achievements holds, if it was changed (D650).</summary>
    public int? AchievementMonsters { get; private set; }

    /// <summary>Gets the mount wanted, if one was chosen (D724).</summary>
    public BreedingChoice? Breeding { get; private set; }

    /// <summary>Gets what happens to the characters that no toast says, by name, if the owner chose (D760).</summary>
    public IReadOnlyList<string>? MutedAlerts { get; private set; }

    /// <summary>Gets the profiles marked with a star, by id (D762).</summary>
    public IReadOnlyList<string> Favorites { get; private set; } = [];

    /// <summary>Gets the host's settings the app changed, by their configuration's keys, which it gives the host as it starts.</summary>
    public IReadOnlyDictionary<string, string?> Host => _host.ToDictionary(setting => setting.Key, string? (setting) => setting.Value, StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets what kept the file from being read as the app started, if anything did.</summary>
    public PreferencesTrouble Trouble { get; private init; }

    /// <summary>Gets from when a price that moves, or a lot that waits, is told (D785).</summary>
    public MarketWatch Market { get; private set; } = new();

    /// <summary>Gets the level wanted for each profession, by character and profession (D786).</summary>
    public IReadOnlyDictionary<string, int> JobGoals { get; private set; } = new Dictionary<string, int>();

    /// <summary>Gets the stop planned at an hour, which a restart does not forget (D796).</summary>
    public StopPlan? Stop { get; private set; }

    /// <summary>Gets whether Windows says what happens while the app is not in front (D798).</summary>
    public NoticeChoice Notices { get; private set; } = new();

    /// <summary>Gets the teams the owner made (D799).</summary>
    public IReadOnlyList<TeamChoice> Teams { get; private set; } = [];

    /// <summary>Gets what the map shows (D806).</summary>
    public MapChoice Map { get; private set; } = new();

    /// <summary>Gets the goals followed: <c>quest:</c>, <c>achievement:</c> or <c>dofus:</c> and the id (D810).</summary>
    public IReadOnlyList<string> Goals { get; private set; } = [];

    /// <summary>Gets the results asked for (D824).</summary>
    public IReadOnlyList<TargetChoice> Targets { get; private set; } = [];

    /// <summary>Gets the sets of results (D829).</summary>
    public IReadOnlyList<SetChoice> Sets { get; private set; } = [];

    /// <summary>Gets the last day each line of the day's list was ticked (D828).</summary>
    public IReadOnlyDictionary<string, DateOnly> Ticked { get; private set; } = new Dictionary<string, DateOnly>();

    /// <summary>Gets what is wanted of the items' lines, by item (D814).</summary>
    public IReadOnlyDictionary<int, SmithAim> Aims { get; private set; } = new Dictionary<int, SmithAim>();

    /// <summary>Gets what may be spent in runes on an item, by server and by its own id in the bags (D816).</summary>
    public IReadOnlyDictionary<string, long> RuneBudgets { get; private set; } = new Dictionary<string, long>();

    /// <summary>Gets how large and how close the texts are (D819).</summary>
    public DisplayChoice Display { get; private set; } = new();

    /// <summary>Gets the tables as they were left, by name (D819).</summary>
    public IReadOnlyDictionary<string, TableChoice> Tables { get; private set; } = new Dictionary<string, TableChoice>();

    /// <summary>Gets the pages' filters, by page and property (D820).</summary>
    public IReadOnlyDictionary<string, string> Filters { get; private set; } = new Dictionary<string, string>();

    private AppPreferences(string path, string? language, StudioLayoutState? layout, IReadOnlyDictionary<string, string>? host, IReadOnlyList<string>? folded = null, bool capturesNoticeSeen = false, bool libraryByFolder = false)
    {
        LibraryByFolder = libraryByFolder;
        Path = path;
        Language = language;
        Layout = layout;
        FoldedAssets = folded ?? [];
        CapturesNoticeSeen = capturesNoticeSeen;
        _host = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var (key, value) in host ?? new Dictionary<string, string>())
        {
            if (!string.IsNullOrWhiteSpace(key) && value is not null)
                _host[key] = value;
        }
    }

    /// <summary>Reads what the app remembers.</summary>
    /// <param name="path">The file.</param>
    /// <returns>What it remembers, or nothing when the file is missing or does not read.</returns>
    public static AppPreferences Load(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        if (Read(path) is { } read)
            return read;

        // Unreadable, the file is kept aside for whoever would repair it, and the one before it serves (D733).
        var isUnreadable = File.Exists(path);

        if (isUnreadable)
        {
            try
            {
                File.Copy(path, path + UnreadableSuffix, overwrite: true);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Still said to be unreadable below.
            }
        }

        var before = Read(path + PreviousSuffix);

        return new AppPreferences(path, before?.Language, before?.Layout, before?._host, before?.FoldedAssets, before?.CapturesNoticeSeen is true, before?.LibraryByFolder is true)
        {
            Tabs = before?.Tabs,
            AchievementMonsters = before?.AchievementMonsters,
            Breeding = before?.Breeding,
            MutedAlerts = before?.MutedAlerts,
            Favorites = before?.Favorites ?? [],
            Market = before?.Market ?? new(),
            JobGoals = before?.JobGoals ?? new Dictionary<string, int>(),
            Stop = before?.Stop,
            Notices = before?.Notices ?? new(),
            Teams = before?.Teams ?? [],
            Map = before?.Map ?? new(),
            Goals = before?.Goals ?? [],
            Targets = before?.Targets ?? [],
            Sets = before?.Sets ?? [],
            Ticked = before?.Ticked ?? new Dictionary<string, DateOnly>(),
            Aims = before?.Aims ?? new Dictionary<int, SmithAim>(),
            RuneBudgets = before?.RuneBudgets ?? new Dictionary<string, long>(),
            Display = before?.Display ?? new(),
            Tables = before?.Tables ?? new Dictionary<string, TableChoice>(),
            Filters = before?.Filters ?? new Dictionary<string, string>(),
            Trouble = !isUnreadable ? PreferencesTrouble.None : before is null ? PreferencesTrouble.Lost : PreferencesTrouble.Previous,
        };
    }

    private static AppPreferences? Read(string path)
    {
        try
        {
            var stored = JsonSerializer.Deserialize<Stored>(File.ReadAllText(path));

            return new AppPreferences(path, stored?.Language, stored?.Layout, stored?.Host, stored?.FoldedAssets, stored?.CapturesNoticeSeen is true, stored?.LibraryByFolder is true) { Tabs = stored?.Tabs, AchievementMonsters = stored?.AchievementMonsters, Breeding = stored?.Breeding is { Options: not null } breeding ? breeding : null, MutedAlerts = stored?.MutedAlerts, Favorites = stored?.Favorites ?? [], Market = stored?.Market ?? new(), JobGoals = stored?.JobGoals ?? new Dictionary<string, int>(), Stop = stored?.Stop, Notices = stored?.Notices ?? new(), Teams = stored?.Teams ?? [], Map = stored?.Map ?? new(), Goals = stored?.Goals ?? [], Targets = stored?.Targets ?? [], Sets = stored?.Sets ?? [], Ticked = stored?.Ticked ?? new Dictionary<string, DateOnly>(), Aims = stored?.Aims ?? new Dictionary<int, SmithAim>(), RuneBudgets = stored?.RuneBudgets ?? new Dictionary<string, long>(), Display = stored?.Display ?? new(), Tables = stored?.Tables ?? new Dictionary<string, TableChoice>(), Filters = stored?.Filters ?? new Dictionary<string, string>() };
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    /// <summary>Remembers the language the app is in.</summary>
    /// <param name="language"><c>fr</c> or <c>en</c>.</param>
    public void RememberLanguage(string language)
    {
        Language = language;
        Save();
    }

    /// <summary>Remembers the studio's layout, or forgets it to give the default back.</summary>
    /// <param name="layout">The layout, or <see langword="null"/> for the default.</param>
    public void RememberLayout(StudioLayoutState? layout)
    {
        Layout = layout;
        Save();
    }

    /// <summary>Remembers the editor's tabs and the bottom panel's, for the next start (D542).</summary>
    /// <param name="tabs">The tabs.</param>
    public void RememberTabs(StudioTabsState tabs)
    {
        ArgumentNullException.ThrowIfNull(tabs);

        if (Tabs is { } kept && kept.Shown == tabs.Shown && kept.Bottom == tabs.Bottom && kept.Open.SequenceEqual(tabs.Open))
            return;

        Tabs = tabs;
        Save();
    }

    /// <summary>Remembers the assets' folders folded.</summary>
    /// <param name="folded">The folders, relative to the project's.</param>
    public void RememberFoldedAssets(IReadOnlyCollection<string> folded)
    {
        ArgumentNullException.ThrowIfNull(folded);

        FoldedAssets = [.. folded.Order(StringComparer.OrdinalIgnoreCase)];
        Save();
    }

    /// <summary>Remembers whether the Library shows the project in its folders (D515).</summary>
    /// <param name="byFolder">Whether it does, rather than by kind.</param>
    public void RememberLibraryByFolder(bool byFolder)
    {
        LibraryByFolder = byFolder;
        Save();
    }

    /// <summary>Remembers the most monsters a group attacked for the achievements holds (D650).</summary>
    /// <param name="most">How many.</param>
    public void RememberAchievementMonsters(int most)
    {
        AchievementMonsters = most;
        Save();
    }

    /// <summary>Remembers what the map shows (D806).</summary>
    /// <param name="map">It.</param>
    public void RememberMap(MapChoice map)
    {
        if (Map.IsSame(map))
            return;

        Map = map;
        Save();
    }

    /// <summary>Remembers the goals followed (D810).</summary>
    /// <param name="goals">Them, in order.</param>
    public void RememberGoals(IEnumerable<string> goals)
    {
        Goals = [.. goals];
        Save();
    }

    /// <summary>Remembers what is wanted of an item's lines (D814).</summary>
    /// <param name="itemId">The item.</param>
    /// <param name="aim">It, or <see langword="null"/> to follow a model again.</param>
    public void RememberAim(int itemId, SmithAim? aim)
    {
        var aims = new Dictionary<int, SmithAim>(Aims);

        if (aim is null)
            aims.Remove(itemId);
        else
            aims[itemId] = aim;

        Aims = aims;
        Save();
    }

    /// <summary>Remembers what may be spent in runes on an item (D816).</summary>
    /// <param name="item">The item, by server and by its own id.</param>
    /// <param name="budget">The kamas, 0 for no limit.</param>
    public void RememberRuneBudget(string item, long budget)
    {
        var budgets = new Dictionary<string, long>(RuneBudgets);

        if (budget > 0)
            budgets[item] = budget;
        else
            budgets.Remove(item);

        RuneBudgets = budgets;
        Save();
    }

    /// <summary>Remembers how large and how close the texts are (D819).</summary>
    /// <param name="display">It.</param>
    public void RememberDisplay(DisplayChoice display)
    {
        Display = display;
        Save();
    }

    /// <summary>Remembers a table as it was left (D819).</summary>
    /// <param name="name">The table.</param>
    /// <param name="choice">It, or <see langword="null"/> for the table's own.</param>
    public void RememberTable(string name, TableChoice? choice)
    {
        Tables = With(Tables, name, choice);
        Save();
    }

    /// <summary>Remembers a page's filter (D820).</summary>
    /// <param name="name">The page and the property.</param>
    /// <param name="value">Its value, or <see langword="null"/> for the page's own.</param>
    public void RememberFilter(string name, string? value)
    {
        if (Filters.GetValueOrDefault(name) == value)
            return;

        Filters = With(Filters, name, value);
        Save();
    }

    private static Dictionary<string, T> With<T>(IReadOnlyDictionary<string, T> held, string name, T? value)
        where T : class
    {
        var next = new Dictionary<string, T>(held);

        if (value is null)
            next.Remove(name);
        else
            next[name] = value;

        return next;
    }

    /// <summary>Remembers the mount wanted (D724).</summary>
    /// <param name="breeding">It, and what its plan counts on.</param>
    public void RememberBreeding(BreedingChoice breeding)
    {
        if (Breeding == breeding)
            return;

        Breeding = breeding;
        Save();
    }

    /// <summary>Remembers what no toast says (D760).</summary>
    /// <param name="kinds">What happens, by name.</param>
    public void RememberMutedAlerts(IEnumerable<string> kinds)
    {
        MutedAlerts = [.. kinds.Order(StringComparer.Ordinal)];
        Save();
    }

    /// <summary>Remembers the profiles marked with a star (D762).</summary>
    /// <param name="profiles">Their ids.</param>
    public void RememberFavorites(IEnumerable<string> profiles)
    {
        Favorites = [.. profiles];
        Save();
    }

    /// <summary>Remembers that the player has read the notice of the recorded sessions.</summary>
    public void RememberCapturesNoticeSeen()
    {
        CapturesNoticeSeen = true;
        Save();
    }

    /// <summary>Remembers the host's settings, for its next start.</summary>
    /// <param name="settings">The settings by their configuration's keys; one with no value is forgotten, the host's default back.</param>
    public void RememberHost(IReadOnlyDictionary<string, string?> settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        foreach (var (key, value) in settings)
        {
            if (value is null)
                _host.Remove(key);
            else
                _host[key] = value;
        }

        Save();
    }

    /// <summary>Remembers from when a price that moves, or a lot that waits, is told.</summary>
    /// <param name="market">The thresholds.</param>
    public void RememberMarket(MarketWatch market)
    {
        if (Market == market)
            return;

        Market = market;
        Save();
    }

    /// <summary>Remembers the levels wanted for the professions.</summary>
    /// <param name="goals">The levels, by character and profession.</param>
    public void RememberJobGoals(IReadOnlyDictionary<string, int> goals)
    {
        JobGoals = new Dictionary<string, int>(goals);
        Save();
    }

    /// <summary>Remembers the stop planned.</summary>
    /// <param name="stop">The stop, or <see langword="null"/> for none.</param>
    public void RememberStop(StopPlan? stop)
    {
        if (Stop == stop)
            return;

        Stop = stop;
        Save();
    }

    /// <summary>Remembers whether Windows says what happens.</summary>
    /// <param name="notices">The choice.</param>
    public void RememberNotices(NoticeChoice notices)
    {
        if (Notices == notices)
            return;

        Notices = notices;
        Save();
    }

    /// <summary>Keeps the teams.</summary>
    /// <param name="teams">Them all.</param>
    public void RememberTeams(IEnumerable<TeamChoice> teams)
    {
        Teams = [.. teams];
        Save();
    }

    /// <summary>Keeps the results asked for.</summary>
    /// <param name="targets">Them all.</param>
    public void RememberTargets(IEnumerable<TargetChoice> targets)
    {
        Targets = [.. targets];
        Save();
    }

    /// <summary>Keeps the sets of results.</summary>
    /// <param name="sets">Them all.</param>
    public void RememberSets(IEnumerable<SetChoice> sets)
    {
        Sets = [.. sets];
        Save();
    }

    /// <summary>Keeps that a line of the day's list was done by hand.</summary>
    /// <param name="line">The line.</param>
    /// <param name="day">The day.</param>
    public void RememberTicked(string line, DateOnly day)
    {
        Ticked = new Dictionary<string, DateOnly>(Ticked) { [line] = day };
        Save();
    }

    private void Save()
    {
        try
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);

            var written = Path + ".tmp";

            File.WriteAllText(written, JsonSerializer.Serialize(new Stored(Language, Layout, _host.Count > 0 ? _host : null, FoldedAssets.Count > 0 ? FoldedAssets : null, CapturesNoticeSeen ? true : null, LibraryByFolder ? true : null, Tabs, AchievementMonsters, Breeding, MutedAlerts, Favorites.Count > 0 ? Favorites : null, Market == new MarketWatch() ? null : Market, JobGoals.Count > 0 ? JobGoals : null, Stop, Notices == new NoticeChoice() ? null : Notices, Teams.Count > 0 ? Teams : null, Map.IsSame(new MapChoice()) ? null : Map, Goals.Count > 0 ? Goals : null, Aims.Count > 0 ? Aims : null, RuneBudgets.Count > 0 ? RuneBudgets : null, Display == new DisplayChoice() ? null : Display, Tables.Count > 0 ? Tables : null, Filters.Count > 0 ? Filters : null, Targets.Count > 0 ? Targets : null, Ticked.Count > 0 ? Ticked : null, Sets.Count > 0 ? Sets : null), _json));

            // Put whole in place of the last, which is kept: a machine that stops here never leaves half a file.
            if (File.Exists(Path))
                File.Replace(written, Path, Path + PreviousSuffix, ignoreMetadataErrors: true);
            else
                File.Move(written, Path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Forgetting a preference does no harm: the app goes on, and the host keeps what it runs with.
        }
    }

    private sealed record Stored(string? Language, StudioLayoutState? Layout, IReadOnlyDictionary<string, string>? Host, IReadOnlyList<string>? FoldedAssets = null, bool? CapturesNoticeSeen = null, bool? LibraryByFolder = null, StudioTabsState? Tabs = null, int? AchievementMonsters = null, BreedingChoice? Breeding = null, IReadOnlyList<string>? MutedAlerts = null, IReadOnlyList<string>? Favorites = null, MarketWatch? Market = null, IReadOnlyDictionary<string, int>? JobGoals = null, StopPlan? Stop = null, NoticeChoice? Notices = null, IReadOnlyList<TeamChoice>? Teams = null, MapChoice? Map = null, IReadOnlyList<string>? Goals = null, IReadOnlyDictionary<int, SmithAim>? Aims = null, IReadOnlyDictionary<string, long>? RuneBudgets = null, DisplayChoice? Display = null, IReadOnlyDictionary<string, TableChoice>? Tables = null, IReadOnlyDictionary<string, string>? Filters = null, IReadOnlyList<TargetChoice>? Targets = null, IReadOnlyDictionary<string, DateOnly>? Ticked = null, IReadOnlyList<SetChoice>? Sets = null);
}
