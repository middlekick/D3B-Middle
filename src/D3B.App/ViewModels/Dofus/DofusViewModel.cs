using System.Collections.Frozen;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.RegularExpressions;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.App.Controls;
using D3B.App.Hosting;
using D3B.App.Localization;
using D3B.App.ViewModels.Prices;
using D3B.App.ViewModels.Quests;
using D3B.App.ViewModels.Smithmagic;
using D3B.App.ViewModels.Studio;
using D3B.App.ViewModels.Targets;
using D3B.Bot.Archmonsters;
using D3B.Bot.Banks;
using D3B.Bot.Breeding;
using D3B.Bot.Characters;
using D3B.Bot.Fighting;
using D3B.Bot.Fights;
using D3B.Bot.Prices;
using D3B.Bot.Quests;
using D3B.Data;
using D3B.Data.Achievements;
using D3B.Data.Texts;
using D3B.Data.World;
using D3B.Studio.Assets;
using D3B.Studio.Behaviors;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.App.ViewModels.Dofus;

/// <summary>
/// The goals' tab (D716, D810): every Dofus and every quest or achievement followed, each on the same sheet, with the quests on its
/// way for the character shown, what they take and the run that does them; the collections, what the goals share, and the steps left
/// to the player.
/// </summary>
internal sealed partial class DofusViewModel : ObservableObject
{
    // What the game's data give no source: said from the guide's page, in the app's own words (D715).
    private const int Kaliptus = 8_072;
    private const int Cacao = 20_987;
    private const int DomDePin = 27_803;
    private const int Jyfus = 30_356;

    private readonly BotsViewModel _bots;
    private readonly ProfilesViewModel _profiles;
    private readonly Toasts _toasts;
    private readonly AppPreferences? _preferences;
    private readonly HashSet<int> _toggled = [];
    private IServiceProvider? _services;
    private GameTables? _tables;
    private GameTexts? _texts;
    private QuestPlanner? _planner;
    private PriceBook? _prices;
    private BankLedger? _banks;
    private GameIcons? _icons;
    private ItemOrigins? _origins;
    private SmithmagicNames? _names;
    private FarmEstimator? _estimator;
    private QuestBook? _book;
    private QuestWords? _words;
    private CultureInfo? _culture;
    private CharacterKey? _chosen;
    private IReadOnlyList<DofusRowViewModel> _all = [];
    private DofusPath? _path;
    private (object?, object?, object?, object?, object?) _said;
    private (object?, object?, object?) _counted;

    /// <summary>Gets the app's texts.</summary>
    public Localizer Localizer { get; }

    /// <summary>Gets the results asked for (D824).</summary>
    public TargetsViewModel Targets { get; }

    /// <summary>Gets the results asked for together (D829).</summary>
    public SetsViewModel Sets { get; }

    /// <summary>Gets the characters in game.</summary>
    public ObservableCollection<QuestCharacterViewModel> Characters { get; } = [];

    /// <summary>Gets the character whose way shows, or <see langword="null"/> when none is in game.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCharacter))]
    public partial BotViewModel? Character { get; private set; }

    /// <summary>Gets the Dofus shown, by level, those without a known source last.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<DofusRowViewModel> Rows { get; private set; } = [];

    /// <summary>Gets the Dofus on the right.</summary>
    [ObservableProperty]
    public partial DofusRowViewModel? Selected { get; private set; }

    /// <summary>Gets or sets what the names or the effects shown contain.</summary>
    [ObservableProperty]
    public partial string Query { get; set; } = "";

    /// <summary>Gets or sets whether only those the character has not show.</summary>
    [ObservableProperty]
    public partial bool OnlyMissing { get; set; }

    /// <summary>Gets the quests of the Dofus shown, in the order to do them.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<DofusStepViewModel> Steps { get; private set; } = [];

    /// <summary>Gets or sets whether the steps hang under the one that waits for them, rather than follow one another.</summary>
    [ObservableProperty]
    public partial bool IsTree { get; set; } = true;

    /// <summary>Gets what the goal takes on a line: the steps by hand, the dungeons, the time and the cost.</summary>
    [ObservableProperty]
    public partial string FactsText { get; private set; } = "";

    /// <summary>Gets how many steps are done, and how many quests come from before.</summary>
    [ObservableProperty]
    public partial string StepsText { get; private set; } = "";

    /// <summary>Gets what its quests ask of the character.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasAsks))]
    public partial IReadOnlyList<DofusAskViewModel> Asks { get; private set; } = [];

    /// <summary>Gets the items its quests take.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<QuestNeedViewModel> Needs { get; private set; } = [];

    /// <summary>Gets how many are lacking and what they cost.</summary>
    [ObservableProperty]
    public partial string NeedsText { get; private set; } = "";

    /// <summary>Gets what a run is about to do: what it costs, how long it takes and what stays by hand.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<string> Summary { get; private set; } = [];

    /// <summary>Gets the steps the player does.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasManual))]
    public partial IReadOnlyList<string> Manual { get; private set; } = [];

    /// <summary>Gets or sets whether the run may buy what its quests lack.</summary>
    [ObservableProperty]
    public partial bool AllowsPurchases { get; set; }

    /// <summary>Gets or sets the most it spends, in kamas.</summary>
    [ObservableProperty]
    public partial decimal? Budget { get; set; } = new QuestSettings().Budget;

    /// <summary>Gets or sets the most an item is bought at, in percent of its average price.</summary>
    [ObservableProperty]
    public partial decimal? MostShare { get; set; } = new QuestSettings().MostShare;

    /// <summary>Gets how many Dofus the character has.</summary>
    [ObservableProperty]
    public partial string CountText { get; private set; } = "";

    /// <summary>Gets what a run does, or why none can start.</summary>
    [ObservableProperty]
    public partial string PlayTip { get; private set; } = "";

    /// <summary>Gets whether the character can start.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PlayCommand))]
    public partial bool IsReady { get; private set; }

    /// <summary>Gets whether the Dofus shown has something left the bot does.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PlayCommand), nameof(MakeProfileCommand))]
    public partial bool HasWay { get; private set; }

    /// <summary>Gets whether the game's data are read.</summary>
    [ObservableProperty]
    public partial bool IsAvailable { get; private set; }

    /// <summary>Gets what shows.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSheets), nameof(IsTargets), nameof(IsSets), nameof(IsCollections), nameof(IsCommon), nameof(IsByHand))]
    public partial GoalsTab Tab { get; private set; }

    /// <summary>Gets whether the sheets show.</summary>
    public bool IsSheets => Tab is GoalsTab.Sheets;

    /// <summary>Gets whether the results asked for show.</summary>
    public bool IsTargets => Tab is GoalsTab.Targets;

    /// <summary>Gets whether the results asked for together show.</summary>
    public bool IsSets => Tab is GoalsTab.Sets;

    /// <summary>Gets whether the collections show.</summary>
    public bool IsCollections => Tab is GoalsTab.Collections;

    /// <summary>Gets whether what the goals share shows.</summary>
    public bool IsCommon => Tab is GoalsTab.Common;

    /// <summary>Gets whether the steps left to the player show.</summary>
    public bool IsByHand => Tab is GoalsTab.ByHand;

    /// <summary>Gets whether a character's way shows.</summary>
    public bool HasCharacter => Character is not null;

    /// <summary>Gets whether its quests ask something of the character.</summary>
    public bool HasAsks => Asks.Count > 0;

    /// <summary>Gets whether a step is the player's.</summary>
    public bool HasManual => Manual.Count > 0;

    /// <summary>Initializes a new instance of the <see cref="DofusViewModel"/> class.</summary>
    /// <param name="localizer">The app's texts.</param>
    /// <param name="bots">The characters.</param>
    /// <param name="profiles">The profiles, one of which may be made of a Dofus.</param>
    /// <param name="toasts">Says what was started.</param>
    /// <param name="preferences">What the app remembers, or <see langword="null"/> to remember nothing.</param>
    public DofusViewModel(Localizer localizer, BotsViewModel bots, ProfilesViewModel profiles, Toasts toasts, AppPreferences? preferences = null)
    {
        _preferences = preferences;
        _followed = [.. preferences?.Goals ?? []];
        Localizer = localizer;
        _bots = bots;
        _profiles = profiles;
        _toasts = toasts;
        Targets = new TargetsViewModel(localizer, bots, preferences);
        Sets = new SetsViewModel(localizer, preferences, Targets) { SheetRequested = ShowSheetOf, TargetsRequested = () => ShowTab(GoalsTab.Targets) };
        KeptFilters.Attach(this, preferences, "Dofus", nameof(OnlyMissing));
    }

    [GeneratedRegex(@"\{\{[^{}]*?::(.*?)\}\}")]
    private static partial Regex Links();

    // The server sends the quests moments after the character: an empty list is one not sent yet.
    private static CharacterState? Known(CharacterState? state)
    {
        return state is not null && (state.FinishedQuests.Count > 0 || state.Quests.Count > 0 || state.FinishedAchievements.Count > 0) ? state : null;
    }

    /// <summary>Reads the characters and how far the one shown is, in the language chosen.</summary>
    /// <param name="services">The host's services, once it runs.</param>
    public void Refresh(IServiceProvider? services)
    {
        if (services is not null && _services is null)
        {
            _services = services;
            _tables = services.GetService<GameTables>();
            _texts = services.GetService<GameTexts>();
            _prices = services.GetService<PriceBook>();
            _banks = services.GetService<BankLedger>();
            _icons = GameIcons.Of(_tables);

            if (_tables is not null && services.GetService<GameWorld>() is { } world)
            {
                _estimator = services.GetService<D3B.Data.Maps.GameMaps>() is null ? null : services.GetService<FarmEstimator>();
                _origins = new ItemOrigins(Localizer, _tables, _texts, world, _estimator);
                _words = new QuestWords(Localizer, _tables, _texts, world);
                _book = services.GetService<QuestBook>() ?? new QuestBook();
                _harvest = services.GetService<SoulHarvest>();
                _stables = services.GetService<BreedingBook>();
                _names = new SmithmagicNames(Localizer, _tables, _texts);
                _planner = services.GetService<QuestPlanner>() ?? new QuestPlanner(_tables.Quests, world.Atlas, _book, _tables.Dungeons);
                IsAvailable = true;
            }
        }

        if (!IsAvailable)
            return;

        var relabelled = !Localizer.Culture.Equals(_culture);

        if (relabelled)
        {
            _culture = Localizer.Culture;
            Read();
        }

        ReadCharacters();
        Targets.Refresh(services, Character);

        // Each of its results asks for its ways: read while it shows alone.
        if (IsSets)
            Sets.Refresh(services, Character);

        var state = Character?.Bot.State;
        var said = (Character, state?.Quests, state?.FinishedQuests, state?.FinishedAchievements, (object?)state?.Level);

        // The state's collections are immutable: the same ones say the same thing. Every way is found anew only as a quest moves.
        if (relabelled || !Equals(said, _said))
        {
            _said = said;
            Stand();
        }
        else if (!Equals(Counted(), _counted))
        {
            ReadHeld();
            ReadSelected();
        }

        ReadPlay();
        ReadHands();
        ReadTab();
    }

    private string Name(int nameId, int id)
    {
        return _names!.Text(nameId, id);
    }

    private void Read()
    {
        var selected = Selected?.Key;
        var rows = new List<(DofusRowViewModel Row, int Level)>();

        foreach (var source in _tables!.Dofus.Sources.Span)
        {
            var level = _tables.Items.TryGetItem(source.ItemId, out var item) ? item.Level : 0;

            rows.Add((new DofusRowViewModel(source, _names!.Item(source.ItemId), Show)
            {
                Icon = _icons?.Item(source.ItemId),
                LevelText = Localizer.Format("QuestsLevel", level),
                Effects = EffectsOf(source),
                Origin = OriginOf(source),
            }, level));
        }

        foreach (var key in _followed)
        {
            if (GoalOf(key) is { } goal)
                rows.Add((goal, 0));
        }

        foreach (var (row, _) in rows)
            row.IsFollowed = _followed.Contains(row.Key);

        _all = [.. rows.OrderByDescending(row => row.Row.IsFollowed).ThenByDescending(row => row.Row.Source.IsKnown).ThenBy(row => row.Level).ThenBy(row => row.Row.Name, StringComparer.Create(Localizer.Culture, true)).Select(row => row.Row)];
        Selected = _all.FirstOrDefault(row => row.Key == selected) ?? (_all is [var first, ..] ? first : null);
    }

    private List<string> EffectsOf(in DofusSource source)
    {
        var effects = new List<string>();

        foreach (var line in _tables!.ItemLines.LinesOf(source.ItemId))
            effects.Add($"{(line.Max > line.Min ? $"{line.Min} – {line.Max}" : line.Min)} {_names!.Effect(line.EffectId)}");

        // The client's markup names a spell or an item: {{spell,8395,1::Pourpre Profond}}.
        if (source.PowerId > 0 && Links().Replace(Name(source.PowerId, source.PowerId), "$1").Trim() is { Length: > 0 } power)
            effects.Add(power);

        return effects;
    }

    private string OriginOf(in DofusSource source)
    {
        if (source.QuestId > 0 && _tables!.Quests.TryGetQuest(source.QuestId, out var quest))
            return Localizer.Format("DofusByQuest", Name(quest.NameId, quest.Id));

        foreach (var achievement in _tables!.Dofus.Achievements.Achievements.Span)
        {
            if (achievement.Id == source.AchievementId)
                return Localizer.Format("DofusByAchievement", Name(achievement.NameId, achievement.Id));
        }

        return Localizer[source.ItemId switch
        {
            Kaliptus => "DofusLostKaliptus",
            Cacao => "DofusLostCacao",
            DomDePin => "DofusLostDomDePin",
            Jyfus => "DofusLostJyfus",
            _ => "DofusLost",
        }];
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

    private void ShowCharacter(BotViewModel bot)
    {
        _chosen = bot.Bot.Key;
        Characters.Clear();
        Refresh(null);
    }

    // Those of the character's own server (D736).
    private FrozenDictionary<int, long> PricesHere()
    {
        return (_prices?.For(Character?.Bot.State.ServerId) ?? PriceSheet.Empty).Prices;
    }

    private (object?, object?, object?) Counted()
    {
        return (Character?.Bot.State.Inventory, PricesHere(), Bank());
    }

    private KnownBank? Bank()
    {
        return Character is { } character && _banks is not null && _banks.TryGet(character.Bot.Key.AccountId, character.Bot.State.ServerId, out var bank) ? bank : null;
    }

    private Dictionary<int, long> Held(bool isWornToo)
    {
        var held = new Dictionary<int, long>();

        foreach (var item in Character?.Bot.State.Inventory.Values.Where(item => isWornToo || !item.IsWorn) ?? [])
            held[item.ItemId] = held.GetValueOrDefault(item.ItemId) + item.Quantity;

        if (Bank() is { } bank)
        {
            foreach (var (item, count) in bank.Items)
                held[item] = held.GetValueOrDefault(item) + count;
        }

        return held;
    }

    private DofusPath PathOf(DofusRowViewModel row)
    {
        return DofusPath.Of(_tables!, _planner!, row.Source, Known(Character?.Bot.State), DateTimeOffset.UtcNow, _book!.Times);
    }

    private void Stand()
    {
        var isKnown = Known(Character?.Bot.State) is not null;

        foreach (var row in _all)
        {
            var path = PathOf(row);
            var isObtained = isKnown && path.Steps.Count > 0 && path.DoneCount == path.Steps.Count;

            row.Say(
                isObtained ? Localizer["DofusObtained"] : isKnown && path.Steps.Count > 0 ? $"{path.DoneCount} / {path.Steps.Count}" : "",
                isKnown && path.Steps.Count > 0 ? (double)path.DoneCount / path.Steps.Count : 0,
                isObtained);
        }

        ReadHeld();
        Show();
        ReadSelected();
    }

    private void ReadHeld()
    {
        var held = Held(true);

        foreach (var row in _all.Where(row => held.GetValueOrDefault(row.Source.ItemId) > 0))
            row.Say(Localizer["DofusHeld"], 1, true);

        CountText = HasCharacter ? Localizer.Format("DofusCount", _all.Count(row => row.IsDone && !row.IsGoal), _all.Count(row => !row.IsGoal)) : Localizer.Plural("DofusCountNobody", _all.Count(row => !row.IsGoal));
    }

    private void Show()
    {
        var query = Query.Trim();
        var compare = Localizer.Culture.CompareInfo;

        bool IsNamed(string name)
        {
            return compare.IndexOf(name, query, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;
        }

        IReadOnlyList<DofusRowViewModel> shown = [.. _all.Where(row => !(OnlyMissing && row.IsDone) && (query.Length is 0 || IsNamed(row.Name) || IsNamed(row.EffectText)))];

        // The same rows stay as they are: drawn anew under the mouse, one would lose its click.
        if (!shown.SequenceEqual(Rows))
            Rows = shown;

        foreach (var row in _all)
            row.IsSelected = row == Selected;
    }

    private bool ShowSheetOf(int itemId)
    {
        if (_all.FirstOrDefault(row => row.Source.ItemId == itemId) is not { } row)
            return false;

        ShowTab(GoalsTab.Sheets);
        Show(row);

        return true;
    }

    private void Show(DofusRowViewModel chosen)
    {
        if (chosen != Selected)
            _toggled.Clear();

        Selected = chosen;
        Show();
        ReadSelected();
    }

    private void ReadSelected()
    {
        _counted = Counted();

        if (Selected is not { } row)
            return;

        var path = _path = PathOf(row);
        var state = Known(Character?.Bot.State);

        ReadSteps(path);
        ReadAsks(path);

        var lacks = ReadNeeds(path, state);
        var span = path.Span + lacks.Gathering;
        var isOcre = row.Source.QuestId is SoulHarvest.QuestId;

        // The Ocre's quest is the archmonsters' run, which has its own tab: no other quest brings its souls.
        var played = path.QuestsLeft.Where(id => _tables!.Quests.TryGetQuest(id, out var quest) && (isOcre || _planner!.AutomationOf(quest) is not QuestAutomation.Manual)).ToList();
        var high = state?.Level is { } level ? played.Count(id => _tables!.Quests.TryGetQuest(id, out var quest) && quest.Level > level) : 0;

        var hunted = path.Steps.Count(step => step is { IsDone: false, MonsterId: > 0, Automation: not QuestAutomation.Manual });
        var byHand = path.Steps.Where(step => step is { IsDone: false, Automation: QuestAutomation.Manual } && !(isOcre && step.QuestId > 0)).ToList();

        HasWay = played.Count > 0 || hunted > 0;
        Manual = [.. byHand.Select(step => HintOf(path, step, state) is { Length: > 0 } hint ? $"{StepName(step)} : {hint}" : StepName(step))];

        var facts = new List<string>();

        if (byHand.Count > 0)
            facts.Add(Localizer.Plural("DofusFactsByHand", byHand.Count));

        if (path.Dungeons.Count > 0)
            facts.Add(Localizer.Plural("DofusFactsDungeons", path.Dungeons.Count));

        if (!isOcre && span.Usual > TimeSpan.Zero)
            facts.Add(TimeText(path, span));

        if (lacks.Cost > 0)
            facts.Add(Localizer.Format("QuestsNeedsCost", lacks.Cost.ToString("N0", _culture)));

        FactsText = string.Join(" · ", facts);

        var summary = new List<string>();

        if (isOcre)
            summary.Add(Localizer["DofusSummaryOcre"]);
        else if (played.Count > high)
            summary.Add(Localizer.Plural("DofusSummaryQuests", played.Count - high));

        if (high > 0)
            summary.Add(Localizer.Plural("DofusSummaryHigh", high));

        if (hunted > 0)
            summary.Add(Localizer.Plural("DofusSummaryHunt", hunted));

        if (!isOcre && HasWay)
            summary.Add(Localizer.Format(path.IsTimeMeasured ? "DofusSummaryTimeMeasured" : "DofusSummaryTimeRound", TimeText(path, span)));

        if (!isOcre && lacks.Untimed > 0)
            summary.Add(Localizer.Plural("DofusSummaryUntimed", lacks.Untimed));

        if (!isOcre && played.Count > 0)
            summary.Add(NeedsText + (lacks.Unpriced > 0 ? " · " + Localizer.Plural("DofusSummaryUnpriced", lacks.Unpriced) : ""));

        summary.Add(Localizer["DofusSummaryReward"]);
        Summary = summary;
    }

    private string TimeText(DofusPath path, QuestSpan span)
    {
        return Hours(span.Least) == Hours(span.Most) ? Hours(span.Usual) : Localizer.Format("DofusTimeBetween", Hours(span.Usual), Hours(span.Least), Hours(span.Most)) + (path.IsTimeMeasured ? "" : " " + Localizer["DofusTimeFragile"]);
    }

    private string Hours(TimeSpan time)
    {
        return time < TimeSpan.FromHours(1) ? Localizer["DofusUnderAnHour"] : Localizer.Plural("DofusHours", (int)Math.Round(time.TotalHours));
    }

    private string StepName(DofusStep step)
    {
        return step.NameId > 0 ? Name(step.NameId, step.QuestId) : _names!.Item(step.ItemId);
    }

    private void ReadSteps(DofusPath path)
    {
        var state = Known(Character?.Bot.State);
        var held = path.Steps.ToLookup(step => path.Steps.Any(other => other.QuestId > 0 && other.QuestId == step.ForId) ? step.ForId : 0);
        var steps = new List<DofusStepViewModel>();

        void Add(DofusStep step, int depth)
        {
            var canFold = IsTree && step.QuestId > 0 && held.Contains(step.QuestId);

            // What is done is folded, and the way left is open, until told otherwise.
            var isOpen = canFold && !step.IsDone != _toggled.Contains(step.QuestId);

            steps.Add(StepOf(path, step, state, depth, canFold, isOpen));

            if (!isOpen)
                return;

            foreach (var before in held[step.QuestId])
                Add(before, depth + 1);
        }

        foreach (var step in IsTree ? held[0] : path.Steps)
            Add(step, 0);

        Steps = steps;

        var asked = path.Steps.Count(step => !step.IsAsked);

        StepsText = path.Steps.Count is 0 ? Localizer["DofusNoSteps"]
            : Localizer.Format("DofusSteps", path.DoneCount, path.Steps.Count) + (asked > 0 ? " · " + Localizer.Plural("DofusStepsBefore", asked) : "");
    }

    private DofusStepViewModel StepOf(DofusPath path, DofusStep step, CharacterState? state, int depth, bool canFold, bool isOpen)
    {
        var said = new List<string>();

        if (_tables!.Quests.TryGetQuest(step.QuestId, out var quest))
            said.Add(Localizer.Format("QuestsLevel", quest.Level));

        if (!step.IsAsked)
            said.Add(Localizer["DofusBefore"]);

        if (!step.IsDone)
        {
            said.Add(Localizer[step.QuestId is SoulHarvest.QuestId ? "DofusLeadSouls"
                : step.MonsterId > 0 ? $"QuestAutomation{step.Automation}"
                : step.QuestId is 0 ? "DofusLeadByHand"
                : step.Automation is QuestAutomation.Partial && _planner!.NeedsGuide(quest) ? "QuestLeadGuide"
                : $"QuestLead{step.Automation}"]);
        }

        var hint = HintOf(path, step, state);

        if (!step.IsDone && step.QuestId > 0 && path.CountBehind(step.QuestId) is > 0 and var behind)
            hint += (hint.Length > 0 ? " · " : "") + Localizer.Plural("DofusHintOpens", behind);

        return new DofusStepViewModel(() => Fold(step.QuestId))
        {
            Quests = [step.QuestId],
            Name = StepName(step),
            Automation = step.Automation,
            AutomationText = string.Join(" · ", said),
            Hint = hint,
            IsDone = step.IsDone,
            IsCurrent = step.IsUnderWay,
            Depth = depth,
            CanFold = canFold,
            IsOpen = isOpen,
        };
    }

    // What the player does for a step, or what it waits for; nothing for what the bot goes and does.
    private string HintOf(DofusPath path, DofusStep step, CharacterState? state)
    {
        if (step.IsDone)
            return "";

        if (step.QuestId is 0)
        {
            return step.ItemId > 0 ? Localizer.Format("DofusHintItem", _names!.Item(step.ItemId))
                : step.MonsterId is 0 ? Localizer["DofusHintEvent"]
                : step.Automation is QuestAutomation.Manual ? Localizer["DofusHintMonster"]
                : "";
        }

        if (path.Before(step.QuestId) is { } before)
            return Localizer.Format("QuestHintAfter", StepName(before));

        if (!_tables!.Quests.TryGetQuest(step.QuestId, out var quest))
            return "";

        if (state is not null && quest.Level > state.Level)
            return Localizer.Format("QuestsNoteLevel", quest.Level);

        if (step.Automation is not QuestAutomation.Manual || step.QuestId is SoulHarvest.QuestId)
            return "";

        foreach (var objective in _tables.Quests.ObjectivesOf(quest))
        {
            if (_planner!.AutomationOf(quest, objective) is QuestAutomation.Manual && !(state is not null && _planner.ProgressOf(state, objective.Id) > 0))
                return Localizer.Format("QuestHintDo", _words!.Step(objective));
        }

        return Localizer["QuestHintTake"];
    }

    private void Fold(int questId)
    {
        if (!_toggled.Add(questId))
            _toggled.Remove(questId);

        if (_path is { } path)
            ReadSteps(path);
    }

    private void ReadAsks(DofusPath path)
    {
        var held = Held(true);
        var asks = new List<DofusAskViewModel>();

        foreach (var asked in path.Requirements)
        {
            var isMet = asked.Kind is DofusRequirementKind.Item ? HasCharacter ? held.GetValueOrDefault(asked.Id) > 0 : null : asked.IsMet;

            asks.Add(new DofusAskViewModel(
                asked.Kind switch
                {
                    DofusRequirementKind.Level => Localizer.Format("DofusAskLevel", asked.Level),
                    DofusRequirementKind.Job when asked.Id is 0 => Localizer.Format("DofusAskAnyJob", asked.Level),
                    DofusRequirementKind.Job => Localizer.Format("DofusAskJob", _tables!.Jobs.TryGetJob(asked.Id, out var job) ? Name(job.NameId, job.Id) : $"#{asked.Id}", asked.Level),
                    DofusRequirementKind.Item => Localizer.Format("DofusAskItem", _names!.Item(asked.Id), QuestName(asked.QuestId)),
                    DofusRequirementKind.Side => Localizer.Format("DofusAskSide", QuestName(asked.QuestId)),
                    DofusRequirementKind.Subscription => Localizer["DofusAskSubscription"],
                    _ => Localizer.Format("DofusAskOther", QuestName(asked.QuestId)),
                },
                isMet is true,
                isMet is false));
        }

        foreach (var id in path.Dungeons)
        {
            if (_tables!.Dungeons.TryGetDungeon(id, out var dungeon))
                asks.Add(new DofusAskViewModel(Localizer.Format("DofusAskDungeon", Name(dungeon.NameId, dungeon.Id), dungeon.OptimalLevel), false, false));
        }

        Asks = asks;
    }

    private string QuestName(int id)
    {
        return _tables!.Quests.TryGetQuest(id, out var quest) ? Name(quest.NameId, id) : $"#{id}";
    }

    private DofusLacks ReadNeeds(DofusPath path, CharacterState? state)
    {
        var lacks = LacksOf(path.QuestsLeft, state);
        var needs = lacks.Needs.Select(need => new QuestNeedViewModel
        {
            Icon = _icons?.Item(need.Need.ItemId),
            Name = _names!.Item(need.Need.ItemId),
            Count = $"{(need.Need.Count - need.Missing).ToString("N0", _culture)} / {need.Need.Count.ToString("N0", _culture)}",
            Missing = need.Missing,
            Where = _origins!.Of(need.Need.ItemId).Text,
            Cost = need.Cost > 0 ? Localizer.Format("PricesKamas", need.Cost.ToString("N0", _culture)) : "",
            Quests = string.Join("\n", need.Need.Quests.Select(QuestName)),
        }).ToList();
        var lacking = needs.Count(need => !need.IsHeld);

        Needs = [.. needs.OrderBy(need => need.IsHeld)];
        NeedsText = needs.Count is 0 ? Localizer["QuestsNeedsNone"]
            : lacking is 0 ? Localizer["QuestsNeedsHeld"]
            : Localizer.Plural("QuestsNeedsLacking", lacking) + (lacks.Cost > 0 ? " · " + Localizer.Format("QuestsNeedsCost", lacks.Cost.ToString("N0", _culture)) : "");

        return lacks;
    }

    // What quests take that is not held: what it costs, and how long to get it oneself.
    private DofusLacks LacksOf(IEnumerable<int> quests, CharacterState? state)
    {
        var held = Held(false);
        var prices = PricesHere();
        var needs = new List<(QuestNeed Need, long Missing, long Cost)>();
        var (unpriced, untimed) = (0, 0);
        var gathering = default(QuestSpan);

        foreach (var need in QuestNeeds.Of(_tables!, _planner!, quests, state))
        {
            var missing = Math.Max(0, need.Count - held.GetValueOrDefault(need.ItemId));
            var cost = missing * prices.GetValueOrDefault(need.ItemId);

            needs.Add((need, missing, cost));

            if (missing is 0)
                continue;

            unpriced += cost is 0 ? 1 : 0;

            if (GatherTime.Of(_tables!, _estimator, need.ItemId, missing, _book!.Times) is { } time)
                gathering += time;
            else
                untimed++;
        }

        return new DofusLacks(needs, needs.Sum(need => need.Cost), unpriced, gathering, untimed);
    }

    private void ReadPlay()
    {
        IsReady = Character is { IsActivityRunning: false };
        PlayTip = Character is not { } character ? Localizer["QuestsPlayNobody"]
            : character.IsActivityRunning ? Localizer.Format("QuestsPlayBusy", character.Name)
            : Localizer["DofusPlayTip"];
    }

    partial void OnQueryChanged(string value)
    {
        Show();
    }

    partial void OnIsTreeChanged(bool value)
    {
        if (_path is { } path)
            ReadSteps(path);
    }

    partial void OnOnlyMissingChanged(bool value)
    {
        Show();
    }

    // The quests left at the moment of the click: what is done stays done, so that a run starts where the last one stopped.
    private (string ActivityId, object Settings) Chosen()
    {
        if (Selected!.Source.QuestId is SoulHarvest.QuestId)
            return (OcreModule.ActivityId, new OcreSettings { Souls = OcreSouls.Both });

        // A monsters' achievement is the fights' own, as the quests' tab plays it.
        if (_path!.Steps.Any(step => step.MonsterId > 0))
        {
            var fights = new FightSettings { Mode = FightMode.Achievements, Achievements = [Selected.Source.AchievementId], Challenges = ChallengePlay.Hard };

            fights.MostMonsters = _preferences?.AchievementMonsters ?? fights.MostMonsters;

            return (FightingModule.ActivityId, fights);
        }

        return (QuestsModule.ActivityId, new QuestSettings
        {
            Mode = QuestMode.Chosen,
            Quests = _path.QuestsLeft,
            WhenBlocked = QuestBlocking.Next,
            AllowPurchases = AllowsPurchases,
            Budget = (int)(Budget ?? 0),
            MostShare = (int)(MostShare ?? 100),
        });
    }

    private bool CanPlay()
    {
        return IsReady && HasWay;
    }

    [RelayCommand(CanExecute = nameof(CanPlay))]
    private void Play()
    {
        if (Selected is not { } row || Character is not { } character)
            return;

        var (activityId, settings) = Chosen();

        Play(character, row.Name, activityId, settings);
        ReadPlay();
    }

    // As the quests' tab: the given behavior with what is chosen as its values, a profile that is never written.
    private void Play(BotViewModel character, string name, string activityId, object settings)
    {
        if (_profiles.Activities.FirstOrDefault(choice => choice.Definition?.Id == activityId) is not { Definition: { } definition } || _profiles.BehaviorOf(definition) is not { } behavior)
            return;

        character.Play(new ProfileAsset { Id = AssetLibrary.NewId(), Name = name, Behavior = behavior.Id, Values = ProfileForms.ValuesOf(behavior, definition.Settings.Write(settings)) }, definition);
        _toasts.Show(character.Error is { } error ? new Toast(error, Tone.Danger) : new Toast(Localizer.Format("QuestsStarted", character.Name, name), Tone.Success));
    }

    [RelayCommand(CanExecute = nameof(HasWay))]
    private void MakeProfile()
    {
        var (activityId, settings) = Chosen();

        if (_profiles.Activities.FirstOrDefault(choice => choice.Definition?.Id == activityId) is not { Definition: { } definition } activity)
            return;

        var name = Selected!.Name;
        var free = name;

        for (var number = 2; _profiles.IsTaken(free, null); number++)
            free = $"{name} {number}";

        _profiles.Create(free, activity, definition.Settings.Write(settings));
    }
}
