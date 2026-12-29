using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.App.Controls;
using D3B.App.Hosting;
using D3B.App.Localization;
using D3B.Bot.Characters;
using D3B.Bot.Fighting;
using D3B.Bot.Fights;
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

    /// <summary>Gets the character whose quests show, or <see langword="null"/> when none is in game.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCharacter))]
    public partial BotViewModel? Character { get; private set; }

    /// <summary>Gets what is listed.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsMonsters), nameof(IsQuests), nameof(IsQuestAchievements))]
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

    /// <summary>Gets whether no row shows.</summary>
    public bool IsEmpty => Rows.Count is 0;

    /// <summary>Gets whether the monsters' achievements are listed.</summary>
    public bool IsMonsters => Tab is QuestTab.Monsters;

    /// <summary>Gets whether the quests are listed.</summary>
    public bool IsQuests => Tab is QuestTab.Quests;

    /// <summary>Gets whether the quests' achievements are listed.</summary>
    public bool IsQuestAchievements => Tab is QuestTab.QuestAchievements;

    private QuestBandViewModel Band => Bands.First(band => band.IsSelected);

    private IReadOnlyList<QuestRowViewModel> All => _rows.GetValueOrDefault(Tab) ?? [];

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
        MostMonsters = preferences?.AchievementMonsters ?? new FightSettings().MostMonsters;
        _preferences = preferences;
        Bands = [new QuestBandViewModel(0, int.MaxValue, Keep) { IsSelected = true }, .. Enumerable.Range(0, LastLevel / BandWidth).Select(band => new QuestBandViewModel((band * BandWidth) + 1, (band + 1) * BandWidth, Keep))];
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

            if (_tables is not null && services.GetService<GameWorld>() is { } world)
                _planner = services.GetService<QuestPlanner>() ?? new QuestPlanner(_tables.Quests, world.Atlas);

            IsAvailable = _planner is not null;
        }

        if (_planner is null || _tables is null)
            return;

        var relabelled = !Localizer.Culture.Equals(_culture);

        if (relabelled)
        {
            _culture = Localizer.Culture;
            Bands[0].Name = Localizer["QuestsEveryLevel"];
            Read(_tables, _planner);
        }

        ReadCharacters();

        var state = Character?.Bot.State;
        var said = (Character, state?.FinishedQuests, state?.Quests, state?.FinishedAchievements, (state?.Level, state?.Spells.Count));

        // The state's sets are immutable: the same ones say the same thing.
        if (relabelled || !Equals(said, _said))
        {
            _said = said;
            Stand(state);
        }

        ReadPlay();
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

        void Keep(QuestTab tab, IEnumerable<QuestRowViewModel> rows, IEnumerable<(int Id, int NameId)> categories)
        {
            IReadOnlyList<QuestRowViewModel> all = [.. rows.OrderBy(row => row.Level).ThenBy(row => row.Name, StringComparer.Create(Localizer.Culture, true))];
            var held = all.Select(row => row.CategoryId).ToHashSet();
            var chosen = shown.GetValueOrDefault(tab);

            _rows[tab] = all;
            _groups[tab] =
            [
                new QuestGroupViewModel(null, Localizer["QuestsEveryZone"], List) { IsSelected = chosen is null },
                .. categories.Where(category => held.Contains(category.Id))
                    .Select(category => new QuestGroupViewModel(category.Id, Name(category.NameId, category.Id), List) { IsSelected = category.Id == chosen })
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
            Keep(QuestTab.Quests, tables.Quests.Quests.ToArray().Select(quest => QuestRow(planner, quest)), tables.Quests.Categories.ToArray().Select(category => (category.Id, category.NameId)));
            Keep(QuestTab.QuestAchievements, tables.QuestAchievements.Achievements.ToArray().Select(achievement => QuestsRow(tables, planner, achievement)), Categories(tables.QuestAchievements));
        }
        finally
        {
            _picking = false;
        }

        Groups = _groups[Tab];
    }

    private static IEnumerable<(int Id, int NameId)> Categories(AchievementCatalog achievements)
    {
        return achievements.Categories.ToArray().Select(category => (category.Id, category.NameId));
    }

    private QuestRowViewModel Row(int id, int categoryId, int nameId, int level, QuestAutomation automation, List<QuestPartViewModel> parts)
    {
        // The Almanax's quest is the one the temple's keeper offers that day, not one of the player's choosing (D646).
        var isAlmanax = parts.Count is 0 && categoryId is QuestCategory.Almanax;

        return new QuestRowViewModel(id, categoryId, Name(nameId, id), level, automation, ReadPicked)
        {
            LevelText = Localizer.Format("QuestsLevel", level),
            AutomationText = Localizer[$"QuestAutomation{automation}"],
            AutomationTip = Localizer[isAlmanax ? "QuestsAlmanaxTip" : $"QuestsTip{automation}"],
            Parts = parts,
            IsOffered = !isAlmanax && automation is not QuestAutomation.Manual,
        };
    }

    private QuestPartViewModel Part(IReadOnlyList<int> quests, string name, QuestAutomation automation)
    {
        return new QuestPartViewModel(quests, name, automation, Localizer[$"QuestAutomation{automation}"]);
    }

    private QuestRowViewModel QuestRow(QuestPlanner planner, in Quest quest)
    {
        return Row(quest.Id, quest.CategoryId, quest.NameId, quest.Level, planner.AutomationOf(quest), []);
    }

    private QuestRowViewModel MonstersRow(GameTables tables, QuestPlanner planner, in Achievement achievement)
    {
        var parts = new List<QuestPartViewModel>();

        foreach (var objective in tables.Achievements.ObjectivesOf(achievement))
        {
            if (objective.MonsterId <= 0)
                continue;

            // A monster that lives on no open map is a dungeon's, where this hunt does not go (D644).
            var name = tables.Monsters.TryGetMonster(objective.MonsterId, out var monster) ? Name(monster.NameId, monster.Id) : $"#{objective.MonsterId}";

            parts.Add(Part([], name, planner.LairsOf(objective.MonsterId).Count > 0 ? QuestAutomation.Automatic : QuestAutomation.Manual));
        }

        return Row(achievement.Id, achievement.CategoryId, achievement.NameId, achievement.Level, Together([.. parts.Select(part => part.Automation)]), parts);
    }

    private QuestRowViewModel QuestsRow(GameTables tables, QuestPlanner planner, in Achievement achievement)
    {
        var parts = new List<QuestPartViewModel>();

        foreach (var objective in tables.QuestAchievements.ObjectivesOf(achievement).ToArray().Where(objective => objective.QuestId > 0).GroupBy(objective => objective.Id, objective => objective.QuestId))
        {
            var quests = objective.Select(id => tables.Quests.TryGetQuest(id, out var quest) ? (Quest?)quest : null).OfType<Quest>().ToList();

            // A quest the pack leaves out is an event's, which the bot does not start.
            if (quests.Count is 0)
                parts.Add(Part([.. objective], $"#{objective.First()}", QuestAutomation.Manual));
            else
                parts.Add(Part([.. objective], string.Join(" / ", quests.Select(quest => Name(quest.NameId, quest.Id)).Distinct()), quests.Max(quest => planner.AutomationOf(quest))));
        }

        return Row(achievement.Id, achievement.CategoryId, achievement.NameId, achievement.Level, Together([.. parts.Select(part => part.Automation)]), parts);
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
                    : (tab is QuestTab.Quests ? state!.FinishedQuests : state!.FinishedAchievements).Contains(row.Id) ? QuestStanding.Done
                    : (tab is QuestTab.Quests ? state.Quests.ContainsKey(row.Id) : done > 0) ? QuestStanding.UnderWay
                    : QuestStanding.ToDo;

                if (standing is QuestStanding.ToDo && tab is QuestTab.Quests && _tables!.Quests.TryGetQuest(row.Id, out var quest) && row.CategoryId is not QuestCategory.Almanax)
                {
                    SayGate(row, gates!.GateOf(quest));

                    continue;
                }

                row.Say(standing, standing is QuestStanding.UnderWay && row.HasParts ? Localizer.Format("QuestsParts", done, row.Parts.Count) : Localizer[$"QuestsStanding{standing}"]);
            }
        }

        Show();
    }

    // What stands before a quest not begun: the quests to finish first, or what keeps it closed (D648).
    private void SayGate(QuestRowViewModel row, QuestGate gate)
    {
        string QuestName(int id)
        {
            return _tables!.Quests.TryGetQuest(id, out var quest) ? Name(quest.NameId, id) : $"#{id}";
        }

        var standing = gate.Access switch { QuestAccess.Waiting => QuestStanding.Waiting, QuestAccess.Closed => QuestStanding.Closed, _ => QuestStanding.ToDo };
        var note = gate switch
        {
            { Access: QuestAccess.Open } => null,
            { Access: QuestAccess.Unsure } => Localizer["QuestsNoteUnsure"],
            { Access: QuestAccess.Waiting } => Localizer.Format("QuestsNoteFirst", string.Join(" → ", gate.First.Select(QuestName))),
            { BlockedBy: > 0 } => Localizer.Format("QuestsNoteBlocked", QuestName(gate.BlockedBy)),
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

        Rows =
        [
            .. rows.Where(row => (category is null || row.CategoryId == category)
                && !(HidesDone && row.IsDone)
                && !(OnlyAutomatic && !row.IsAutomatic)
                && !(OnlyOpen && (row.IsBarred || row.IsDone))
                && (query.Length is 0 || IsNamed(row.Name) || row.Parts.Any(part => IsNamed(part.Name))))
                .OrderBy(Rank),
        ];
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
        IReadOnlyList<int> quests = Tab is QuestTab.Quests
            ? [.. picked.Select(row => row.Id)]
            : [.. picked.SelectMany(row => row.Parts).Where(part => !part.IsDone && part.Automation is not QuestAutomation.Manual).SelectMany(part => part.Quests).Distinct()];

        return (QuestsModule.ActivityId, new QuestSettings { Mode = QuestMode.Chosen, Quests = quests }, Localizer["QuestsQuests"]);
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
        Pick(Rows.Where(row => row.CanPick), true);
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
