using System.Collections.Frozen;
using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.App.Controls;
using D3B.App.Controls.Tables;
using D3B.App.Hosting;
using D3B.App.Localization;
using D3B.App.ViewModels.Prices;
using D3B.App.ViewModels.Studio;
using D3B.Bot.Banks;
using D3B.Bot.Characters;
using D3B.Bot.Fighting;
using D3B.Bot.Fights;
using D3B.Bot.Prices;
using D3B.Bot.Quests;
using D3B.Data;
using D3B.Data.Achievements;
using D3B.Data.Quests;
using D3B.Data.Texts;
using D3B.Data.World;
using D3B.Studio.Assets;
using D3B.Studio.Behaviors;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.App.ViewModels.Quests;

/// <summary>
/// The quests' tab (D647): the monsters' achievements, the quests and the quests' achievements, by zone and by level, what the
/// character finished marked, and the ticked ones played at once or made a profile of.
/// </summary>
/// <remarks>What a character finished is what the server listed as it entered the game: without one in game, nothing is marked.</remarks>
internal sealed partial class QuestsViewModel : ObservableObject
{
    private const int LastLevel = 200;
    private const int BandWidth = 50;
    private const int UnknownBoard = 0;
    private const int MostZones = 3;

    // The courses offered, by the game's own categories: Incarnam, Astrub, both alignments, and Frigost.
    private static readonly int[] _courses = [19, 3, 9, 10, 27];

    private readonly BotsViewModel _bots;
    private readonly ProfilesViewModel _profiles;
    private readonly Toasts _toasts;
    private readonly AppPreferences? _preferences;
    private readonly Dictionary<QuestTab, IReadOnlyList<QuestRowViewModel>> _rows = [];
    private readonly Dictionary<QuestTab, IReadOnlyList<QuestGroupViewModel>> _groups = [];
    private IServiceProvider? _services;
    private GameTables? _tables;
    private GameTexts? _texts;
    private QuestPlanner? _planner;
    private QuestBook? _book;
    private GameWorld? _world;
    private GameTextFormatter? _says;
    private QuestWords? _words;
    private PriceBook? _prices;
    private BankLedger? _banks;
    private ItemOrigins? _origins;
    private GameIcons? _icons;
    private (object? Inventory, object? Prices, object? Bank) _counted;
    private object? _notices;
    private CultureInfo? _culture;
    private CharacterKey? _chosen;
    private (object? Bot, object? Finished, object? Active, object? Achievements, object? Level) _said;
    private bool _picking;

    /// <summary>Gets the app's texts.</summary>
    public Localizer Localizer { get; }

    /// <summary>Gets the characters in game.</summary>
    public ObservableCollection<QuestCharacterViewModel> Characters { get; } = [];

    /// <summary>Gets the bands of levels, every level first.</summary>
    public IReadOnlyList<QuestBandViewModel> Bands { get; }

    /// <summary>Gets the steps the player showed (D773).</summary>
    public QuestLessonsViewModel Lessons { get; }

    /// <summary>Gets where the character's quests are.</summary>
    public QuestRunViewModel Run { get; }

    /// <summary>Gets the ready-made courses.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<QuestCourseViewModel> Courses { get; private set; } = [];

    /// <summary>Gets or sets whether the bot waits for the player once a quest is blocked, rather than going on to the next.</summary>
    [ObservableProperty]
    public partial bool Waits { get; set; } = true;

    /// <summary>Gets or sets whether the quests with a step that has no lead may be ticked and taken.</summary>
    [ObservableProperty]
    public partial bool TakesUnled { get; set; }

    /// <summary>Gets or sets whether the guide's pages are read.</summary>
    [ObservableProperty]
    public partial bool UsesGuide { get; set; } = true;

    /// <summary>Gets or sets whether the notices ticked of one board are taken together.</summary>
    [ObservableProperty]
    public partial bool TakesTogether { get; set; }

    /// <summary>Gets or sets how many minutes a notice's monster is looked for.</summary>
    [ObservableProperty]
    public partial decimal? HuntMinutes { get; set; } = new QuestSettings().HuntMinutes;

    /// <summary>Gets the character whose quests show, or <see langword="null"/> when none is in game.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCharacter))]
    public partial BotViewModel? Character { get; private set; }

    /// <summary>Gets what is listed.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsMonsters), nameof(IsQuests), nameof(IsQuestAchievements), nameof(IsWanted), nameof(PlaysQuests))]
    public partial QuestTab Tab { get; private set; }

    /// <summary>Gets the zones or regions of what is listed, every one first.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<QuestGroupViewModel> Groups { get; private set; } = [];

    /// <summary>Gets the rows shown.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    public partial IReadOnlyList<QuestRowViewModel> Rows { get; private set; } = [];

    /// <summary>Gets or sets what the names shown contain.</summary>
    [ObservableProperty]
    public partial string Query { get; set; } = "";

    /// <summary>Gets or sets whether the finished ones are left out.</summary>
    [ObservableProperty]
    public partial bool HidesDone { get; set; }

    /// <summary>Gets or sets whether only those the bot does alone show.</summary>
    [ObservableProperty]
    public partial bool OnlyAutomatic { get; set; }

    /// <summary>Gets or sets whether only those the character may begin or go on with show (D648).</summary>
    [ObservableProperty]
    public partial bool OnlyOpen { get; set; }

    /// <summary>Gets or sets the most monsters a group attacked for the achievements holds (D650).</summary>
    [ObservableProperty]
    public partial decimal? MostMonsters { get; set; }

    /// <summary>Gets how many are ticked, in words.</summary>
    [ObservableProperty]
    public partial string PickedText { get; private set; } = "";

    /// <summary>Gets the items to have before the ticked quests start, those missing first.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNeeds), nameof(NeedsList))]
    public partial IReadOnlyList<QuestNeedViewModel> Needs { get; private set; } = [];

    /// <summary>Gets the quests to finish before those ticked, in order.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasBefore))]
    public partial IReadOnlyList<string> Before { get; private set; } = [];

    /// <summary>Gets the ticked quests not open to the character yet, and why.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasClosed))]
    public partial IReadOnlyList<string> Closed { get; private set; } = [];

    /// <summary>Gets how many items are missing and what they cost.</summary>
    [ObservableProperty]
    public partial string NeedsText { get; private set; } = "";

    /// <summary>Gets whether quests are ticked, so that something may be to prepare.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsPrepared))]
    public partial bool HasPrepared { get; private set; }

    /// <summary>Gets or sets whether the panel of what to prepare is wanted.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsPrepared))]
    public partial bool Prepares { get; set; } = true;

    /// <summary>Gets what starting the ticked ones does, or why it cannot.</summary>
    [ObservableProperty]
    public partial string PlayTip { get; private set; } = "";

    /// <summary>Gets whether one is ticked.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PlayCommand), nameof(MakeProfileCommand), nameof(UnpickAllCommand))]
    public partial bool HasPicked { get; private set; }

    /// <summary>Gets whether the character can start.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PlayCommand))]
    public partial bool IsReady { get; private set; }

    /// <summary>Gets whether the game's data are read.</summary>
    [ObservableProperty]
    public partial bool IsAvailable { get; private set; }

    /// <summary>Gets whether a character's quests show.</summary>
    public bool HasCharacter => Character is not null;

    /// <summary>Gets the list's columns (D819).</summary>
    public TableLayout Columns { get; }

    /// <summary>Gets whether some of the ticked quests ask for others first.</summary>
    public bool HasBefore => Before.Count > 0;

    /// <summary>Gets whether some of the ticked quests are not open to the character yet.</summary>
    public bool HasClosed => Closed.Count > 0;

    /// <summary>Gets whether the ticked quests ask for items.</summary>
    public bool HasNeeds => Needs.Count > 0;

    /// <summary>Gets whether the panel of what to prepare shows.</summary>
    public bool ShowsPrepared => HasPrepared && Prepares;

    /// <summary>Gets what is still missing, one item a line, to paste elsewhere.</summary>
    public string NeedsList => string.Join(Environment.NewLine, Needs.Where(need => !need.IsHeld).Select(need => $"{need.Missing} × {need.Name}"));

    /// <summary>Gets whether no row shows.</summary>
    public bool IsEmpty => Rows.Count is 0;

    /// <summary>Gets whether the monsters' achievements are listed.</summary>
    public bool IsMonsters => Tab is QuestTab.Monsters;

    /// <summary>Gets whether the quests are listed.</summary>
    public bool IsQuests => Tab is QuestTab.Quests;

    /// <summary>Gets whether the quests' achievements are listed.</summary>
    public bool IsQuestAchievements => Tab is QuestTab.QuestAchievements;

    public bool IsWanted => Tab is QuestTab.Wanted;

    public bool PlaysQuests => Tab is not QuestTab.Monsters;

    private QuestBandViewModel Band => Bands.First(band => band.IsSelected);

    private IReadOnlyList<QuestRowViewModel> All => _rows.GetValueOrDefault(Tab) ?? [];

    /// <summary>Gets or sets what shows a quest or an achievement as a goal to follow (D810).</summary>
    public Action<DofusSource>? Follows { get; set; }

    /// <summary>Initializes a new instance of the <see cref="QuestsViewModel"/> class.</summary>
    /// <param name="localizer">The app's texts.</param>
    /// <param name="bots">The characters.</param>
    /// <param name="profiles">The profiles, one of which may be made of the ticked ones.</param>
    /// <param name="toasts">Says what was started.</param>
    /// <param name="preferences">What the app remembers, or <see langword="null"/> to remember nothing.</param>
    public QuestsViewModel(Localizer localizer, BotsViewModel bots, ProfilesViewModel profiles, Toasts toasts, AppPreferences? preferences = null)
    {
        Localizer = localizer;
        _bots = bots;
        _profiles = profiles;
        _toasts = toasts;
        Run = new QuestRunViewModel(localizer);
        Lessons = new QuestLessonsViewModel(localizer);
        MostMonsters = preferences?.AchievementMonsters ?? new FightSettings().MostMonsters;
        _preferences = preferences;
        Bands = [new QuestBandViewModel(0, int.MaxValue, Keep) { IsSelected = true }, .. Enumerable.Range(0, LastLevel / BandWidth).Select(band => new QuestBandViewModel((band * BandWidth) + 1, (band + 1) * BandWidth, Keep))];
        Columns = new TableLayout(
            "Quests",
            preferences,
            new TableColumn("Pick", "", 24),
            new TableColumn("Name", "ColumnName", 1) { Stretches = true },
            new TableColumn("Level", "ColumnLevel", 56),
            new TableColumn("Automation", "ColumnHow", 136),
            new TableColumn("Standing", "ColumnStanding", 112),
            new TableColumn("Follow", "", 28),
            new TableColumn("Parts", "", 28) { HoldsMenu = true })
        { Sorted = Show };
        KeptFilters.ChooseBand(Bands, preferences, "Quests");
        KeptFilters.Attach(this, preferences, "Quests", nameof(HidesDone), nameof(OnlyAutomatic), nameof(OnlyOpen), nameof(Waits), nameof(UsesGuide), nameof(TakesTogether), nameof(HuntMinutes));
    }

    /// <summary>Reads the characters and what the one shown finished, in the language chosen.</summary>
    /// <param name="services">The host's services, once it runs.</param>
    public void Refresh(IServiceProvider? services)
    {
        if (services is not null && _services is null)
        {
            _services = services;
            _tables = services.GetService<GameTables>();
            _texts = services.GetService<GameTexts>();

            _world = services.GetService<GameWorld>();
            _says = new GameTextFormatter(Localizer, _world, _texts, _tables);
            _prices = services.GetService<PriceBook>();
            _banks = services.GetService<BankLedger>();
            _icons = GameIcons.Of(_tables);

            if (_tables is not null)
                _words = new QuestWords(Localizer, _tables, _texts, _world);

            if (_tables is not null)
                _origins = new ItemOrigins(Localizer, _tables, _texts, _world, services.GetService<D3B.Data.Maps.GameMaps>() is null ? null : services.GetService<FarmEstimator>());

            if (_tables is not null && _world is not null)
            {
                _book = services.GetService<QuestBook>() ?? new QuestBook();
                _planner = services.GetService<QuestPlanner>() ?? new QuestPlanner(_tables.Quests, _world.Atlas, _book, _tables.Dungeons);
            }

            IsAvailable = _planner is not null;
        }

        if (_planner is null || _tables is null)
            return;

        // A notice learned moves from the unknown board to its own.
        var relabelled = !Localizer.Culture.Equals(_culture) || !ReferenceEquals(_notices, _book!.Notices);

        if (relabelled)
        {
            _notices = _book!.Notices;
            _culture = Localizer.Culture;
            Bands[0].Name = Localizer["QuestsEveryLevel"];
            Read(_tables, _planner);
        }

        Lessons.Refresh(_book!, _tables.Quests, _says!, _words!.Quest, objective => _words!.Step(objective), _words!.Npc, _services!.GetService<TimeProvider>() ?? TimeProvider.System);
        ReadCharacters();

        var state = Character?.Bot.State;
        var said = (Character, state?.FinishedQuests, state?.Quests, state?.FinishedAchievements, (state?.Level, state?.Spells.Count));

        // The state's sets are immutable: the same ones say the same thing.
        if (relabelled || !Equals(said, _said))
        {
            _said = said;
            Stand(state);
        }

        // Bought or picked up since, an item is no longer to buy.
        if (HasPrepared && !Equals(_counted, Counted()))
            ReadNeeds(All.Where(row => row.IsPicked).ToList());

        ReadPlay();
        ReadRun();
    }

    /// <summary>Shows a quest, whatever the filters hid: what the search bar opens (D820).</summary>
    /// <param name="name">Its name.</param>
    public void Seek(string name)
    {
        var tab = _rows.GetValueOrDefault(QuestTab.Wanted)?.Any(row => row.Name == name) is true ? QuestTab.Wanted : QuestTab.Quests;

        (HidesDone, OnlyAutomatic, OnlyOpen, Query) = (false, false, false, name);
        ShowTab(tab);
        Keep(Bands[0]);

        if (Groups is [var every, ..])
            List(every);
    }

    private static QuestAutomation Together(IReadOnlyCollection<QuestAutomation> parts)
    {
        return parts.Count is 0 || parts.All(part => part is QuestAutomation.Manual) ? QuestAutomation.Manual
            : parts.All(part => part is QuestAutomation.Automatic) ? QuestAutomation.Automatic
            : QuestAutomation.Partial;
    }

    // Those to go on with, then those open, those that ask for no other first; the finished ones last (D648).
    private int Rank(QuestRowViewModel row)
    {
        return row.Standing switch
        {
            QuestStanding.UnderWay => 0,
            QuestStanding.Waiting => 3,
            QuestStanding.Closed => 4,
            QuestStanding.Done => 5,
            _ => row.HasNote ? 2 : 1,
        };
    }

    private string Name(int nameId, int id)
    {
        return _texts is not null && _texts.TryGet(Localizer.GameLanguage, nameId, out var name) ? name : $"#{id}";
    }

    private void Read(GameTables tables, QuestPlanner planner)
    {
        var picked = _rows.ToDictionary(pair => pair.Key, pair => pair.Value.Where(row => row.IsPicked).Select(row => row.Id).ToHashSet());
        var shown = _groups.ToDictionary(pair => pair.Key, pair => pair.Value.FirstOrDefault(group => group.IsSelected)?.Id);

        void Keep(QuestTab tab, IEnumerable<QuestRowViewModel> rows, IEnumerable<(int Id, string Name)> categories)
        {
            IReadOnlyList<QuestRowViewModel> all = [.. rows.OrderBy(row => row.Level).ThenBy(row => row.Name, StringComparer.Create(Localizer.Culture, true))];
            var held = all.Select(row => row.CategoryId).ToHashSet();
            var chosen = shown.GetValueOrDefault(tab);

            _rows[tab] = all;
            _groups[tab] =
            [
                new QuestGroupViewModel(null, Localizer[tab is QuestTab.Wanted ? "QuestsEveryBoard" : "QuestsEveryZone"], List) { IsSelected = chosen is null },
                .. categories.Where(category => held.Contains(category.Id))
                    .Select(category => new QuestGroupViewModel(category.Id, category.Name, List) { IsSelected = category.Id == chosen })
                    .OrderBy(group => group.Name, StringComparer.Create(Localizer.Culture, true)),
            ];

            if (picked.TryGetValue(tab, out var before))
            {
                foreach (var row in all)
                    row.IsPicked = before.Contains(row.Id);
            }
        }

        _picking = true;

        try
        {
            Keep(QuestTab.Monsters, tables.Achievements.Achievements.ToArray().Select(achievement => MonstersRow(tables, planner, achievement)), Categories(tables.Achievements));
            Keep(QuestTab.Quests, tables.Quests.Quests.ToArray().Where(quest => quest.CategoryId is not QuestCategory.Wanted).Select(quest => QuestRow(planner, quest)), tables.Quests.Categories.ToArray().Select(category => (category.Id, Name(category.NameId, category.Id))));

            var boards = _book!.Notices.Values.Select(notice => notice.MapId).Distinct().Order().Select((mapId, index) => (MapId: mapId, Id: index + 1)).ToDictionary(board => board.MapId, board => board.Id);
            var names = BoardNames(boards.Keys);

            Keep(QuestTab.Wanted, tables.Quests.Quests.ToArray().Where(quest => quest.CategoryId is QuestCategory.Wanted).Select(quest => NoticeRow(tables, planner, quest, boards, names)), [.. boards.Select(board => (board.Value, names[board.Key])), (UnknownBoard, Localizer["QuestsBoardUnknown"])]);
            Keep(QuestTab.QuestAchievements, tables.QuestAchievements.Achievements.ToArray().Select(achievement => QuestsRow(tables, planner, achievement)), Categories(tables.QuestAchievements));
        }
        finally
        {
            _picking = false;
        }

        Groups = _groups[Tab];
        Courses = [.. _courses.Where(id => _rows[QuestTab.Quests].Any(row => row.CategoryId == id)).Select(id => new QuestCourseViewModel(id, _groups[QuestTab.Quests].First(group => group.Id == id).Name, PickCourse))];
    }

    private IEnumerable<(int Id, string Name)> Categories(AchievementCatalog achievements)
    {
        return achievements.Categories.ToArray().Select(category => (category.Id, Name(category.NameId, category.Id)));
    }

    // A militia may hang one on each floor of its house: several maps share a position, and are numbered.
    private Dictionary<long, string> BoardNames(IEnumerable<long> maps)
    {
        return maps.GroupBy(map => _world!.Atlas.TryGetPosition(map, out var position) ? $"{_words!.SubArea(position.SubAreaId)} [{position.X},{position.Y}]" : $"#{map}")
            .SelectMany(same => same.Order().Select((map, index) => (Map: map, Name: same.Count() > 1 ? $"{same.Key} · {index + 1}" : same.Key)))
            .ToDictionary(board => board.Map, board => board.Name);
    }

    private string StepName(int questId, int objectiveId)
    {
        if (!_tables!.Quests.TryGetQuest(questId, out var quest))
            return "";

        // Waiting for the player, the activity has no step of its own under way.
        if (objectiveId is 0 && Character is { } character && character.Bot.State.Quests.TryGetValue(questId, out var progress))
            objectiveId = progress.Objectives.FirstOrDefault();

        return Array.Find(_tables.Quests.ObjectivesOf(quest).ToArray(), objective => objective.Id == objectiveId) is { Id: > 0 } objective ? _words!.Step(objective) : "";
    }

    // Read when the row opens: over a thousand quests have several steps each.
    private List<QuestPartViewModel> Steps(QuestRowViewModel row)
    {
        if (!_tables!.Quests.TryGetQuest(row.Id, out var quest))
            return [];

        var state = Character?.Bot.State;
        var steps = new List<QuestPartViewModel>();

        foreach (var objective in _tables.Quests.ObjectivesOf(quest))
        {
            var progress = state is null ? null : _planner!.ProgressOf(state, objective.Id);
            var automation = _planner!.AutomationOf(quest, objective);
            var step = new QuestPartViewModel([], _words!.Step(objective), automation, Localizer[automation is QuestAutomation.Partial && QuestPlanner.PreyOf(quest, objective) is 0 && _planner.NeedsGuide(quest) ? "QuestLeadGuide" : $"QuestLead{automation}"]);

            step.IsDone = row.IsDone || progress > 0;
            step.IsCurrent = progress is 0;
            steps.Add(step);
        }

        return steps;
    }

    private QuestRowViewModel NoticeRow(GameTables tables, QuestPlanner planner, in Quest quest, Dictionary<long, int> boards, Dictionary<long, string> names)
    {
        var board = _book!.Notices.TryGetValue(quest.Id, out var notice) ? boards[notice.MapId] : UnknownBoard;
        var automation = notice is null ? QuestAutomation.Manual : planner.AutomationOf(quest);
        var level = tables.Monsters.TryGetMonster(quest.WantedMonsterId, out var monster) && tables.Monsters.GradesOf(monster) is [var grade, ..] ? grade.Level : 0;
        var lairs = planner.LairsOf(quest.WantedMonsterId);
        var zones = string.Join(", ", lairs.Take(MostZones).Select(_words!.SubArea)) + (lairs.Count > MostZones ? "…" : "");

        return new QuestRowViewModel(quest.Id, board, Name(quest.NameId, quest.Id), quest.Level, automation, ReadPicked, Steps)
        {
            Follows = row => Follows?.Invoke(new DofusSource(0, 0, row.Id, 0)),
            LevelText = Localizer.Format("QuestsLevel", quest.Level),
            AutomationText = Localizer[notice is null ? "QuestsBoardToOpen" : $"QuestLead{automation}"],
            AutomationTip = Localizer[notice is null ? "QuestsBoardToOpenTip" : "QuestsTipNotice"],
            Detail = string.Join(" · ", new[] { quest.WantedMonsterId > 0 ? Localizer.Format("QuestsPrey", _words!.Monster(quest.WantedMonsterId), level) : "", zones, notice is null ? "" : names[notice.MapId] }.Where(part => part.Length > 0)),
            IsOffered = notice is not null,
        };
    }

    private QuestRowViewModel Row(int id, int categoryId, int nameId, int level, QuestAutomation automation, List<QuestPartViewModel> parts, bool isQuest, bool needsGuide = false)
    {
        // The Almanax's quest is the one the temple's keeper offers that day, not one of the player's choosing (D646).
        var isAlmanax = parts.Count is 0 && categoryId is QuestCategory.Almanax;

        return new QuestRowViewModel(id, categoryId, Name(nameId, id), level, automation, ReadPicked, isQuest && parts.Count is 0 ? Steps : null)
        {
            Follows = row => Follows?.Invoke(isQuest && parts.Count is 0 ? new DofusSource(0, 0, row.Id, 0) : new DofusSource(0, row.Id, 0, 0)),
            LevelText = Localizer.Format("QuestsLevel", level),
            AutomationText = Localizer[needsGuide ? "QuestLeadGuide" : (isQuest ? "QuestLead" : "QuestAutomation") + automation],
            AutomationTip = Localizer[isAlmanax ? "QuestsAlmanaxTip" : needsGuide ? "QuestLeadTipGuide" : (isQuest ? "QuestLeadTip" : "QuestsTip") + automation],
            Parts = parts,
            TakesManual = isQuest && TakesUnled,
            IsOffered = !isAlmanax,
        };
    }

    private QuestPartViewModel Part(IReadOnlyList<int> quests, string name, QuestAutomation automation, bool isQuest)
    {
        return new QuestPartViewModel(quests, name, automation, Localizer[(isQuest ? "QuestLead" : "QuestAutomation") + automation]);
    }

    private QuestRowViewModel QuestRow(QuestPlanner planner, in Quest quest)
    {
        return Row(quest.Id, quest.CategoryId, quest.NameId, quest.Level, planner.AutomationOf(quest), [], true, planner.AutomationOf(quest) is QuestAutomation.Partial && planner.NeedsGuide(quest));
    }

    private QuestRowViewModel MonstersRow(GameTables tables, QuestPlanner planner, in Achievement achievement)
    {
        var parts = new List<QuestPartViewModel>();

        foreach (var objective in tables.Achievements.ObjectivesOf(achievement))
        {
            if (objective.MonsterId <= 0)
                continue;

            // One that lives on no open map is a dungeon's, which the hunt runs with its key (D713).
            var name = tables.Monsters.TryGetMonster(objective.MonsterId, out var monster) ? Name(monster.NameId, monster.Id) : $"#{objective.MonsterId}";

            parts.Add(Part([], name, planner.LairsOf(objective.MonsterId).Count > 0 || planner.DungeonOf(objective.MonsterId) is not null ? QuestAutomation.Automatic : QuestAutomation.Manual, false));
        }

        return Row(achievement.Id, achievement.CategoryId, achievement.NameId, achievement.Level, Together([.. parts.Select(part => part.Automation)]), parts, false);
    }

    private QuestRowViewModel QuestsRow(GameTables tables, QuestPlanner planner, in Achievement achievement)
    {
        var parts = new List<QuestPartViewModel>();

        foreach (var objective in tables.QuestAchievements.ObjectivesOf(achievement).ToArray().Where(objective => objective.QuestId > 0).GroupBy(objective => objective.Id, objective => objective.QuestId))
        {
            var quests = objective.Select(id => tables.Quests.TryGetQuest(id, out var quest) ? (Quest?)quest : null).OfType<Quest>().ToList();

            // A quest the pack leaves out is an event's, which the bot does not start.
            if (quests.Count is 0)
                parts.Add(Part([.. objective], $"#{objective.First()}", QuestAutomation.Manual, true));
            else
                parts.Add(Part([.. objective], string.Join(" / ", quests.Select(quest => Name(quest.NameId, quest.Id)).Distinct()), quests.Max(quest => planner.AutomationOf(quest)), true));
        }

        return Row(achievement.Id, achievement.CategoryId, achievement.NameId, achievement.Level, Together([.. parts.Select(part => part.Automation)]), parts, true);
    }

    private void ReadCharacters()
    {
        var online = _bots.Items.Where(bot => bot.IsConnected).ToList();
        var character = online.FirstOrDefault(bot => bot.Bot.Key == _chosen) ?? online.FirstOrDefault(bot => bot.IsChosen) ?? online.FirstOrDefault();

        if (character == Character && online.SequenceEqual(Characters.Select(row => row.Bot)))
            return;

        Character = character;
        Characters.Clear();

        foreach (var bot in online)
            Characters.Add(new QuestCharacterViewModel(bot, bot == character, ShowCharacter));
    }

    private void Stand(CharacterState? state)
    {
        // Every character has begun a quest by its first minute: an empty list is one the server has not sent yet.
        var known = state is not null && (state.FinishedQuests.Count > 0 || state.Quests.Count > 0 || state.FinishedAchievements.Count > 0);

        var gates = known && _tables is not null && _planner is not null ? QuestGates.Of(_tables.Quests, _planner, _tables.Breeds, state!, DateTimeOffset.UtcNow, QuestAutomation.Partial) : null;

        foreach (var (tab, rows) in _rows)
        {
            foreach (var row in rows)
            {
                foreach (var part in row.Parts)
                    part.IsDone = known && part.Quests.Any(state!.FinishedQuests.Contains);

                var done = row.Parts.Count(part => part.IsDone);
                var standing = !known ? QuestStanding.Unknown
                    : (IsListed(tab) ? state!.FinishedQuests : state!.FinishedAchievements).Contains(row.Id) ? QuestStanding.Done
                    : (IsListed(tab) ? state.Quests.ContainsKey(row.Id) : done > 0) ? QuestStanding.UnderWay
                    : QuestStanding.ToDo;

                if (standing is QuestStanding.ToDo && IsListed(tab) && _tables!.Quests.TryGetQuest(row.Id, out var quest) && row.CategoryId is not QuestCategory.Almanax)
                {
                    SayGate(row, gates!.GateOf(quest));

                    continue;
                }

                // A notice whose monster is beaten is to be brought back.
                if (tab is QuestTab.Wanted && standing is QuestStanding.UnderWay && IsToDeliver(state!, row.Id))
                {
                    row.Say(standing, Localizer["QuestsStandingDeliver"]);

                    continue;
                }

                row.Say(standing, standing is QuestStanding.UnderWay && row.HasParts ? Localizer.Format("QuestsParts", done, row.Parts.Count) : Localizer[$"QuestsStanding{standing}"]);
            }
        }

        Show();
    }

    private static bool IsListed(QuestTab tab)
    {
        return tab is QuestTab.Quests or QuestTab.Wanted;
    }

    private bool IsToDeliver(CharacterState state, int questId)
    {
        if (!_tables!.Quests.TryGetQuest(questId, out var quest) || state.Quests[questId].Objectives is not { IsEmpty: false } active)
            return false;

        foreach (var objective in _tables.Quests.ObjectivesOf(quest))
        {
            if (active.Contains(objective.Id) && QuestPlanner.PreyOf(quest, objective) > 0)
                return false;
        }

        return true;
    }

    private void ReadRun()
    {
        Run.Refresh(Character is { IsActivityRunning: true } character ? character.Bot.Activity?.Activity.Played as QuestActivity : null, _says!, _words!.Quest, StepName, _words!.Item);
    }

    // What stands before a quest not begun: the quests to finish first, or what keeps it closed (D648).
    private void SayGate(QuestRowViewModel row, QuestGate gate)
    {
        var standing = gate.Access switch { QuestAccess.Waiting => QuestStanding.Waiting, QuestAccess.Closed => QuestStanding.Closed, _ => QuestStanding.ToDo };
        var note = gate switch
        {
            { Access: QuestAccess.Open } => null,
            { Access: QuestAccess.Unsure } => Localizer["QuestsNoteUnsure"],
            { Access: QuestAccess.Waiting } => Localizer.Format("QuestsNoteFirst", string.Join(" → ", gate.First.Select(_words!.Quest))),
            { BlockedBy: > 0 } => Localizer.Format("QuestsNoteBlocked", _words!.Quest(gate.BlockedBy)),
            { Unmet: { Code: "PL", Value: { } level } } => Localizer.Format("QuestsNoteLevel", level + 1),
            { Unmet.Code: "PG" } => Localizer["QuestsNoteClass"],
            { Unmet.Code: "PZ" } => Localizer["QuestsNoteSubscription"],
            { Unmet.Code: "PJ" or "Pj" } => Localizer["QuestsNoteJob"],
            { Unmet.Code: "PO" } => Localizer["QuestsNoteItem"],
            _ => Localizer["QuestsNoteOther"],
        };

        row.Say(standing, standing is QuestStanding.Waiting ? Localizer.Plural("QuestsAfter", gate.First.Count) : Localizer[$"QuestsStanding{standing}"], note, gate.First);
    }

    private void Show()
    {
        var band = Band;
        var rows = All.Where(row => row.Level >= band.From && row.Level <= band.To).ToList();
        var known = rows.Any(row => row.Standing is not QuestStanding.Unknown);

        foreach (var group in Groups)
        {
            var held = group.Id is { } id ? rows.Where(row => row.CategoryId == id).ToList() : rows;

            group.Say(known ? held.Count(row => row.IsDone) : null, held.Count);
        }

        var category = Groups.FirstOrDefault(group => group.IsSelected)?.Id;
        var query = Query.Trim();
        var compare = Localizer.Culture.CompareInfo;

        bool IsNamed(string name)
        {
            return compare.IndexOf(name, query, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;
        }

        IReadOnlyList<QuestRowViewModel> shown =
        [
            .. Columns.Order(rows.Where(row => (category is null || row.CategoryId == category)
                && !(HidesDone && row.IsDone)
                && !(OnlyAutomatic && !row.IsAutomatic)
                && !(OnlyOpen && (row.IsBarred || row.IsDone))
                && (query.Length is 0 || IsNamed(row.Name) || row.Parts.Any(part => IsNamed(part.Name)) || (row.Detail is { } detail && IsNamed(detail))))
                .OrderBy(Rank), (row, column) => column switch
                {
                    "Name" => row.Name,
                    "Level" => row.Level,
                    "Automation" => row.AutomationText,
                    _ => row.Standing,
                }),
        ];

        // The same rows stay as they are: drawn anew under the mouse, a box would lose its click.
        if (!shown.SequenceEqual(Rows))
            Rows = shown;

        ReadPicked();
    }

    private void ReadPicked()
    {
        if (_picking)
            return;

        var picked = All.Count(row => row.IsPicked);

        HasPicked = picked > 0;
        PickedText = picked is 0 ? Localizer["QuestsNonePicked"] : Localizer.Plural("QuestsPicked", picked);

        // The quests to do before those ticked come with them (D648).
        var ticked = All.Where(row => row.IsPicked).ToList();
        var before = ticked.SelectMany(row => row.First).Distinct().Count(id => !ticked.Exists(row => row.Id == id));

        if (before > 0)
            PickedText += " " + Localizer.Plural("QuestsPickedBefore", before);

        var closed = ticked.Count(row => row.Standing is QuestStanding.Closed);

        if (closed > 0)
            PickedText += " · " + Localizer.Plural("QuestsPickedClosed", closed);

        ReadNeeds(ticked);
    }

    // Those of the character's own server (D736).
    private FrozenDictionary<int, long> PricesHere()
    {
        return (_prices?.For(Character?.Bot.State.ServerId) ?? PriceSheet.Empty).Prices;
    }

    private (object? Inventory, object? Prices, object? Bank) Counted()
    {
        return (Character?.Bot.State.Inventory, PricesHere(), Character is { } character && _banks is not null && _banks.TryGet(character.Bot.Key.AccountId, character.Bot.State.ServerId, out var bank) ? bank : null);
    }

    // What the ticked quests, and those they bring along, ask to have beforehand (D686).
    private void ReadNeeds(List<QuestRowViewModel> ticked)
    {
        _counted = Counted();

        if (_tables is null || _planner is null || _origins is null || IsMonsters || ticked.Count is 0)
        {
            Needs = [];
            Before = [];
            Closed = [];
            NeedsText = "";
            HasPrepared = false;

            return;
        }

        var state = Character?.Bot.State;
        var asked = IsListed(Tab) ? ticked.Select(row => row.Id) : ticked.SelectMany(row => row.Parts).Where(part => !part.IsDone).SelectMany(part => part.Quests);
        var first = ticked.SelectMany(row => row.First).Distinct().Where(id => !ticked.Exists(row => row.Id == id)).ToList();
        var held = new Dictionary<int, long>();

        foreach (var item in state?.Inventory.Values.Where(item => !item.IsWorn) ?? [])
            held[item.ItemId] = held.GetValueOrDefault(item.ItemId) + item.Quantity;

        if (_counted.Bank is KnownBank bank)
        {
            foreach (var (item, count) in bank.Items)
                held[item] = held.GetValueOrDefault(item) + count;
        }

        var needs = new List<QuestNeedViewModel>();
        long total = 0;

        foreach (var need in QuestNeeds.Of(_tables, _planner, first.Concat(asked), state))
        {
            var missing = Math.Max(0, need.Count - held.GetValueOrDefault(need.ItemId));
            var cost = missing * PricesHere().GetValueOrDefault(need.ItemId);

            total += cost;
            needs.Add(new QuestNeedViewModel
            {
                Icon = _icons?.Item(need.ItemId),
                Name = _words!.Item(need.ItemId),
                Count = $"{(need.Count - missing).ToString("N0", _culture)} / {need.Count.ToString("N0", _culture)}",
                Missing = missing,
                Where = _origins.Of(need.ItemId).Text,
                Cost = cost > 0 ? Localizer.Format("PricesKamas", cost.ToString("N0", _culture)) : "",
                Quests = string.Join("\n", need.Quests.Select(_words!.Quest)),
            });
        }

        var lacking = needs.Count(need => !need.IsHeld);

        Needs = [.. needs.OrderBy(need => need.IsHeld)];
        Before = [.. first.Select(_words!.Quest)];
        Closed = [.. ticked.Where(row => row.Standing is QuestStanding.Closed).Select(row => row.HasNote ? $"{row.Name} · {row.Note}" : row.Name)];
        NeedsText = needs.Count is 0 ? Localizer["QuestsNeedsNone"]
            : lacking is 0 ? Localizer["QuestsNeedsHeld"]
            : Localizer.Plural("QuestsNeedsLacking", lacking) + (total > 0 ? " · " + Localizer.Format("QuestsNeedsCost", total.ToString("N0", _culture)) : "");
        HasPrepared = true;
    }

    private void ReadPlay()
    {
        IsReady = Character is { IsActivityRunning: false };
        PlayTip = Character is not { } character ? Localizer["QuestsPlayNobody"]
            : character.IsActivityRunning ? Localizer.Format("QuestsPlayBusy", character.Name)
            : Localizer.Format("QuestsPlayOn", character.Name);
    }

    /// <summary>Gets what plays the ticked ones: an activity and its settings.</summary>
    private (string ActivityId, object Settings, string Name) Chosen()
    {
        var picked = All.Where(row => row.IsPicked).ToList();

        if (Tab is QuestTab.Monsters)
        {
            // An achievement counts only a fight a challenge was won in: all of them are played for, as the given profile does (D644).
            var settings = new FightSettings { Mode = FightMode.Achievements, Achievements = [.. picked.Select(row => row.Id)], Challenges = ChallengePlay.Hard };

            settings.MostMonsters = (int)(MostMonsters ?? settings.MostMonsters);

            return (FightingModule.ActivityId, settings, Localizer["QuestsMonsters"]);
        }

        // An achievement stands for the quests it still asks for that the bot does some of.
        IReadOnlyList<int> quests = IsListed(Tab)
            ? [.. picked.Select(row => row.Id)]
            : [.. picked.SelectMany(row => row.Parts).Where(part => !part.IsDone).SelectMany(part => part.Quests).Distinct()];

        var chosen = new QuestSettings
        {
            Mode = IsWanted ? QuestMode.Wanted : QuestMode.Chosen,
            Quests = quests,
            WhenBlocked = Waits ? QuestBlocking.Wait : QuestBlocking.Next,

            // One ticked by hand that asks for the player's help is an agreement to give it.
            StartUnled = TakesUnled || picked.Exists(row => row.Automation is QuestAutomation.Manual),
            UseGuide = UsesGuide,
            TakeTogether = IsWanted && TakesTogether,
        };

        chosen.HuntMinutes = (int)(HuntMinutes ?? chosen.HuntMinutes);

        return (QuestsModule.ActivityId, chosen, Localizer[IsWanted ? "QuestsWanted" : "QuestsQuests"]);
    }

    private ActivityChoiceViewModel? ActivityOf(string id)
    {
        return _profiles.Activities.FirstOrDefault(choice => choice.Definition?.Id == id);
    }

    private void List(QuestGroupViewModel chosen)
    {
        foreach (var group in Groups)
            group.IsSelected = group == chosen;

        Show();
    }

    private void Keep(QuestBandViewModel chosen)
    {
        foreach (var band in Bands)
            band.IsSelected = band == chosen;

        KeptFilters.KeepBand(Bands, _preferences, "Quests");
        Show();
    }

    private void ShowCharacter(BotViewModel bot)
    {
        _chosen = bot.Bot.Key;
        Characters.Clear();
        Refresh(null);
    }

    partial void OnQueryChanged(string value)
    {
        Show();
    }

    partial void OnMostMonstersChanged(decimal? value)
    {
        if (value is { } most)
            _preferences?.RememberAchievementMonsters((int)most);
    }

    partial void OnTakesUnledChanged(bool value)
    {
        foreach (var row in _rows.Where(pair => pair.Key is not QuestTab.Monsters).SelectMany(pair => pair.Value))
            row.TakesManual = value;

        // Said again, each tells whether it may be ticked.
        Stand(Character?.Bot.State);
    }

    partial void OnHidesDoneChanged(bool value)
    {
        Show();
    }

    partial void OnOnlyOpenChanged(bool value)
    {
        Show();
    }

    partial void OnOnlyAutomaticChanged(bool value)
    {
        Show();
    }

    [RelayCommand]
    private void ShowTab(QuestTab tab)
    {
        Tab = tab;
        Groups = _groups.GetValueOrDefault(tab) ?? [];
        Show();
    }

    /// <summary>Ticks every row shown the bot does some of.</summary>
    [RelayCommand]
    private void PickAll()
    {
        Pick(Rows.Where(row => row.IsAdvised), true);
    }

    /// <summary>Ticks the notices the character's level opens, whichever their board (D665).</summary>
    [RelayCommand]
    private void PickMine()
    {
        var level = Character?.Bot.State.Level ?? LastLevel;

        Pick(All.Where(row => row.IsAdvised && row.Level <= level), true);
    }

    private void PickCourse(int categoryId)
    {
        ShowTab(QuestTab.Quests);
        Keep(Bands[0]);
        Pick(All, false);
        Pick(All.Where(row => row.CategoryId == categoryId && row.IsAdvised), true);
        List(Groups.First(group => group.Id == categoryId));
    }

    [RelayCommand(CanExecute = nameof(HasPicked))]
    private void UnpickAll()
    {
        Pick(All, false);
    }

    private void Pick(IEnumerable<QuestRowViewModel> rows, bool isPicked)
    {
        _picking = true;

        try
        {
            foreach (var row in rows)
                row.IsPicked = isPicked;
        }
        finally
        {
            _picking = false;
        }

        ReadPicked();
    }

    private bool CanPlay()
    {
        return HasPicked && IsReady;
    }

    [RelayCommand(CanExecute = nameof(CanPlay))]
    private void Play()
    {
        var (id, settings, name) = Chosen();

        if (Character is not { } character || ActivityOf(id) is not { Definition: { } definition } || _profiles.BehaviorOf(definition) is not { } behavior)
            return;

        // The given behavior with the ticked ones as its values: a profile that is never written.
        character.Play(new ProfileAsset { Id = AssetLibrary.NewId(), Name = name, Behavior = behavior.Id, Values = ProfileForms.ValuesOf(behavior, definition.Settings.Write(settings)) }, definition);
        _toasts.Show(character.Error is { } error ? new Toast(error, Tone.Danger) : new Toast(Localizer.Format("QuestsStarted", character.Name, PickedText), Tone.Success));
        ReadPlay();
    }

    [RelayCommand(CanExecute = nameof(HasPicked))]
    private void MakeProfile()
    {
        var (id, settings, name) = Chosen();

        if (ActivityOf(id) is not { Definition: { } definition } activity)
            return;

        var free = name;

        for (var number = 2; _profiles.IsTaken(free, null); number++)
            free = $"{name} {number}";

        _profiles.Create(free, activity, definition.Settings.Write(settings));
    }
}
