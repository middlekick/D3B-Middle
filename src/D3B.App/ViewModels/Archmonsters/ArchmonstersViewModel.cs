using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.App.Controls;
using D3B.App.Controls.Tables;
using D3B.App.Hosting;
using D3B.App.Localization;
using D3B.App.ViewModels.Quests;
using D3B.App.ViewModels.Studio;
using D3B.Bot.Archmonsters;
using D3B.Bot.Banks;
using D3B.Bot.Characters;
using D3B.Data;
using D3B.Data.Texts;
using D3B.Data.World;
using D3B.Studio.Assets;
using D3B.Studio.Behaviors;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.App.ViewModels.Archmonsters;

/// <summary>The archmonsters' tab (D714): every archmonster and guardian "L'éternelle moisson" asks for, what the character holds and gave, where each was last seen, and the runs that go for what is missing.</summary>
internal sealed partial class ArchmonstersViewModel : ObservableObject
{
    private const int LastLevel = 200;
    private const int BandWidth = 50;
    private const int MostZones = 3;

    private readonly BotsViewModel _bots;
    private readonly ProfilesViewModel _profiles;
    private readonly Toasts _toasts;
    private readonly AppPreferences? _preferences;
    private readonly Dictionary<int, ArchmonsterSighting?> _seen = [];
    private IServiceProvider? _services;
    private GameTables? _tables;
    private GameTexts? _texts;
    private GameWorld? _world;
    private SoulHarvest? _harvest;
    private ArchmonsterSightings? _sightings;
    private BankLedger? _banks;
    private CultureInfo? _culture;
    private CharacterKey? _chosen;
    private IReadOnlyList<ArchmonsterRowViewModel> _all = [];
    private (object? Bot, object? Inventory, object? Quests, object? Finished, object? Bank) _said;
    private bool _picking;

    /// <summary>Gets the app's texts.</summary>
    public Localizer Localizer { get; }

    /// <summary>Gets the characters in game.</summary>
    public ObservableCollection<QuestCharacterViewModel> Characters { get; } = [];

    /// <summary>Gets the bands of levels, every level first.</summary>
    public IReadOnlyList<QuestBandViewModel> Bands { get; }

    /// <summary>Gets the character whose souls show, or <see langword="null"/> when none is in game.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCharacter))]
    public partial BotViewModel? Character { get; private set; }

    /// <summary>Gets whether the dungeons' guardians are listed rather than the archmonsters.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsArchmonsters))]
    public partial bool IsGuardians { get; private set; }

    /// <summary>Gets the quest's steps, all of them first.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<QuestGroupViewModel> Stages { get; private set; } = [];

    /// <summary>Gets the rows shown.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    public partial IReadOnlyList<ArchmonsterRowViewModel> Rows { get; private set; } = [];

    /// <summary>Gets or sets what the names or the zones shown contain.</summary>
    [ObservableProperty]
    public partial string Query { get; set; } = "";

    /// <summary>Gets or sets whether only those missing show.</summary>
    [ObservableProperty]
    public partial bool OnlyMissing { get; set; }

    /// <summary>Gets or sets whether only those of the step the character is at show.</summary>
    [ObservableProperty]
    public partial bool OnlyCurrent { get; set; }

    /// <summary>Gets or sets how many souls of each ticked archmonster are captured.</summary>
    [ObservableProperty]
    public partial decimal? Copies { get; set; } = 1;

    /// <summary>Gets or sets whether an archmonster held already is captured too when met.</summary>
    [ObservableProperty]
    public partial bool Duplicates { get; set; }

    /// <summary>Gets or sets whether the stones and keys lacking are taken from the bank.</summary>
    [ObservableProperty]
    public partial bool UsesBank { get; set; } = true;

    /// <summary>Gets how many are missing, held and given, and how many are ticked.</summary>
    [ObservableProperty]
    public partial string CountText { get; private set; } = "";

    /// <summary>Gets what a run does, or why none can start.</summary>
    [ObservableProperty]
    public partial string PlayTip { get; private set; } = "";

    /// <summary>Gets what is not known yet: the bank or the quest's step not read; empty for nothing.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasUnread))]
    public partial string Unread { get; private set; } = "";

    /// <summary>Gets whether one is ticked.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PlayPickedCommand), nameof(UnpickAllCommand))]
    public partial bool HasPicked { get; private set; }

    /// <summary>Gets whether the character can start.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PlayPickedCommand), nameof(PlayMissingCommand), nameof(PlayAllCommand))]
    public partial bool IsReady { get; private set; }

    /// <summary>Gets whether the game's data are read.</summary>
    [ObservableProperty]
    public partial bool IsAvailable { get; private set; }

    /// <summary>Gets whether a character's souls show.</summary>
    public bool HasCharacter => Character is not null;

    /// <summary>Gets the list's columns (D819).</summary>
    public TableLayout Columns { get; }

    /// <summary>Gets whether the archmonsters are listed.</summary>
    public bool IsArchmonsters => !IsGuardians;

    /// <summary>Gets whether something is not known yet.</summary>
    public bool HasUnread => Unread.Length > 0;

    /// <summary>Gets whether no row shows.</summary>
    public bool IsEmpty => Rows.Count is 0;

    /// <summary>Initializes a new instance of the <see cref="ArchmonstersViewModel"/> class.</summary>
    /// <param name="localizer">The app's texts.</param>
    /// <param name="bots">The characters.</param>
    /// <param name="profiles">The profiles, one of which may be made of what is chosen.</param>
    /// <param name="toasts">Says what was started.</param>
    /// <param name="preferences">What the app remembers, or <see langword="null"/> to remember nothing.</param>
    public ArchmonstersViewModel(Localizer localizer, BotsViewModel bots, ProfilesViewModel profiles, Toasts toasts, AppPreferences? preferences = null)
    {
        Localizer = localizer;
        _bots = bots;
        _profiles = profiles;
        _toasts = toasts;
        _preferences = preferences;
        Bands = [new QuestBandViewModel(0, int.MaxValue, Keep) { IsSelected = true }, .. Enumerable.Range(0, LastLevel / BandWidth).Select(band => new QuestBandViewModel((band * BandWidth) + 1, (band + 1) * BandWidth, Keep))];
        Columns = new TableLayout(
            "Archmonsters",
            preferences,
            new TableColumn("Pick", "", 24),
            new TableColumn("Name", "ColumnMonster", 1) { Stretches = true },
            new TableColumn("Level", "ColumnLevel", 92),
            new TableColumn("Stage", "ColumnStage", 72),
            new TableColumn("Standing", "ColumnStanding", 104),
            new TableColumn("Seek", "", 84) { HoldsMenu = true })
        { Sorted = Show };
        KeptFilters.ChooseBand(Bands, preferences, "Archmonsters");
        KeptFilters.Attach(this, preferences, "Archmonsters", nameof(OnlyMissing), nameof(OnlyCurrent), nameof(Copies), nameof(Duplicates), nameof(UsesBank));
    }

    /// <summary>Reads the characters, what the one shown holds, and where the archmonsters were seen, in the language chosen.</summary>
    /// <param name="services">The host's services, once it runs.</param>
    public void Refresh(IServiceProvider? services)
    {
        if (services is not null && _services is null)
        {
            _services = services;
            _tables = services.GetService<GameTables>();
            _texts = services.GetService<GameTexts>();
            _world = services.GetService<GameWorld>();
            _harvest = services.GetService<SoulHarvest>();
            _sightings = services.GetService<ArchmonsterSightings>();
            _banks = services.GetService<BankLedger>();
            IsAvailable = _tables is not null && _world is not null && _harvest is not null;
        }

        if (!IsAvailable)
            return;

        var relabelled = !Localizer.Culture.Equals(_culture);

        if (relabelled)
        {
            _culture = Localizer.Culture;
            Bands[0].Name = Localizer["QuestsEveryLevel"];
            Read();
        }

        ReadCharacters();

        var state = Character?.Bot.State;
        var bank = Character is { } character && _banks is not null && _banks.TryGet(character.Bot.Key.AccountId, character.Bot.State.ServerId, out var known) ? known : null;
        var said = (Character, state?.Inventory, state?.Quests, state?.FinishedQuests, bank);

        // The state's collections are immutable: the same ones say the same thing.
        if (relabelled || !Equals(said, _said))
        {
            _said = said;
            Stand(state, bank);
        }

        ReadSeen(relabelled);
        ReadPlay();
    }

    private string Name(int nameId, int id)
    {
        return _texts is not null && _texts.TryGet(Localizer.GameLanguage, nameId, out var name) ? name : $"#{id}";
    }

    private string SubAreaName(int id)
    {
        return _world!.Atlas.TryGetSubArea(id, out var subArea) ? Name(subArea.NameId, id) : $"#{id}";
    }

    private void Read()
    {
        var picked = _all.Where(row => row.IsPicked).Select(row => row.Target.MonsterId).ToHashSet();
        var stage = Stages.FirstOrDefault(group => group.IsSelected)?.Id;

        _picking = true;
        _all = [.. _harvest!.Targets.Select(Row)];

        foreach (var row in _all)
            row.IsPicked = picked.Contains(row.Target.MonsterId);

        _picking = false;
        ReadStages(stage);
    }

    private ArchmonsterRowViewModel Row(SoulTarget target)
    {
        var zones = target.SubAreas.Take(MostZones).Select(SubAreaName).ToList();

        return new ArchmonsterRowViewModel(target, Name(target.NameId, target.MonsterId), ReadPicked, row => Play([row]))
        {
            LevelText = target.LeastLevel == target.MostLevel ? Localizer.Format("QuestsLevel", target.LeastLevel) : Localizer.Format("QuestsLevel", $"{target.LeastLevel}–{target.MostLevel}"),
            Where = target.IsGuardian
                ? _tables!.Dungeons.TryGetDungeon(target.DungeonId, out var dungeon) ? Localizer.Format("ArchmonstersDungeon", Name(dungeon.NameId, dungeon.Id), dungeon.OptimalLevel) : Localizer["ArchmonstersNoDungeon"]
                : zones.Count is 0 ? Localizer["ArchmonstersNoZone"] : string.Join(", ", zones) + (target.SubAreas.Length > MostZones ? "…" : ""),
            Origin = _tables!.Monsters.TryGetMonster(target.OriginalId, out var original) ? Localizer.Format("ArchmonstersOrigin", Name(original.NameId, original.Id)) : "",
            StageText = target.Stage > 0 ? Localizer.Format("ArchmonstersStage", target.Stage) : "",
        };
    }

    private void ReadStages(int? selected)
    {
        Stages =
        [
            new QuestGroupViewModel(null, Localizer["ArchmonstersEveryStage"], Show) { IsSelected = selected is null },
            .. _all.Where(row => row.Target.IsGuardian == IsGuardians).Select(row => row.Target.Stage).Distinct().OrderBy(stage => stage is 0 ? int.MaxValue : stage)
                .Select(stage => new QuestGroupViewModel(stage, stage is 0 ? Localizer["ArchmonstersOutOfQuest"] : Localizer.Format("ArchmonstersStage", stage), Show) { IsSelected = stage == selected }),
        ];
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

    private void Stand(CharacterState? state, KnownBank? bank)
    {
        var held = state is null ? [] : _harvest!.Held(state, bank);

        foreach (var row in _all)
        {
            SoulStanding? standing = state is null ? null : _harvest!.StandingOf(row.Target, state, held);
            var count = held.GetValueOrDefault(row.Target.MonsterId);

            row.Say(standing, standing is null ? "" : standing is SoulStanding.Held or SoulStanding.Given && count > 0
                ? Localizer.Format($"ArchmonstersStanding{standing}Count", count)
                : Localizer[$"ArchmonstersStanding{standing}"]);
        }

        // The server names the quest without its step until its details are asked for: by the game as its journal shows it, by a run.
        var unread = new List<string>();

        if (state is not null && state.Quests.TryGetValue(SoulHarvest.QuestId, out var progress) && progress.StepId is null)
            unread.Add(Localizer["ArchmonstersStepUnread"]);

        if (state is not null && bank is null)
            unread.Add(Localizer["ArchmonstersBankUnread"]);

        Unread = string.Join(" ", unread);
        Show();
    }

    private void ReadSeen(bool relabelled)
    {
        foreach (var row in _all)
        {
            var seen = _sightings?.LastOf(row.Target.MonsterId);

            if (seen is null || (!relabelled && Equals(_seen.GetValueOrDefault(row.Target.MonsterId), seen)))
                continue;

            _seen[row.Target.MonsterId] = seen;
            row.SeenText = _world!.Atlas.TryGetPosition(seen.MapId, out var position)
                ? Localizer.Format("ArchmonstersSeen", $"[{position.X},{position.Y}]", SubAreaName(position.SubAreaId), seen.At.ToLocalTime().ToString("g", _culture))
                : Localizer.Format("ArchmonstersSeen", $"#{seen.MapId}", "", seen.At.ToLocalTime().ToString("g", _culture));
        }
    }

    private void Show()
    {
        var band = Bands.First(band => band.IsSelected);
        var stage = Stages.FirstOrDefault(group => group.IsSelected)?.Id;
        var current = _all.Where(row => row.Target.Stage > 0 && !row.IsDone).Select(row => row.Target.Stage).DefaultIfEmpty().Min();
        var listed = _all.Where(row => row.Target.IsGuardian == IsGuardians).ToList();
        var query = Query.Trim();
        var compare = Localizer.Culture.CompareInfo;

        bool IsNamed(string name)
        {
            return compare.IndexOf(name, query, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;
        }

        foreach (var group in Stages)
        {
            var rows = group.Id is { } id ? listed.Where(row => row.Target.Stage == id).ToList() : listed;

            group.Say(HasCharacter ? rows.Count(row => row.IsHeld || row.IsDone) : null, rows.Count);
        }

        IReadOnlyList<ArchmonsterRowViewModel> shown =
        [
            .. Columns.Order(listed.Where(row => (stage is null || row.Target.Stage == stage)
                && row.Target.MostLevel >= band.From && row.Target.LeastLevel <= band.To
                && !(OnlyMissing && !row.IsMissing)
                && !(OnlyCurrent && row.Target.Stage != current)
                && (query.Length is 0 || IsNamed(row.Name) || IsNamed(row.Origin) || IsNamed(row.Where) || row.Target.SubAreas.Any(zone => IsNamed(SubAreaName(zone))))), (row, column) => column switch
            {
                "Name" => row.Name,
                "Level" => row.Target.LeastLevel,
                "Stage" => row.Target.Stage is 0 ? null : row.Target.Stage,
                _ => row.Standing,
            }),
        ];

        // The same rows stay as they are: drawn anew under the mouse, a box would lose its click.
        if (!shown.SequenceEqual(Rows))
            Rows = shown;

        ReadPicked();
    }

    private void Show(QuestGroupViewModel chosen)
    {
        foreach (var group in Stages)
            group.IsSelected = group == chosen;

        Show();
    }

    private void Keep(QuestBandViewModel chosen)
    {
        foreach (var band in Bands)
            band.IsSelected = band == chosen;

        KeptFilters.KeepBand(Bands, _preferences, "Archmonsters");
        Show();
    }

    private void ReadPicked()
    {
        if (_picking)
            return;

        var listed = _all.Where(row => row.Target.IsGuardian == IsGuardians).ToList();
        var picked = _all.Count(row => row.IsPicked);

        HasPicked = picked > 0;
        CountText = (HasCharacter
            ? Localizer.Format("ArchmonstersCount", listed.Count(row => row.IsMissing), listed.Count(row => row.IsHeld), listed.Count(row => row.IsDone))
            : Localizer.Format("ArchmonstersCountNobody", listed.Count)) + (picked > 0 ? " · " + Localizer.Plural("QuestsPicked", picked) : "");
    }

    private void ReadPlay()
    {
        IsReady = Character is { IsActivityRunning: false };
        PlayTip = Character is not { } character ? Localizer["QuestsPlayNobody"]
            : character.IsActivityRunning ? Localizer.Format("QuestsPlayBusy", character.Name)
            : Localizer.Format("QuestsPlayOn", character.Name);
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

    partial void OnOnlyMissingChanged(bool value)
    {
        Show();
    }

    partial void OnOnlyCurrentChanged(bool value)
    {
        Show();
    }

    [RelayCommand]
    private void ShowGuardians(bool guardians)
    {
        IsGuardians = guardians;
        ReadStages(null);
        Show();
    }

    [RelayCommand(CanExecute = nameof(HasPicked))]
    private void UnpickAll()
    {
        _picking = true;

        foreach (var row in _all)
            row.IsPicked = false;

        _picking = false;
        ReadPicked();
    }

    private OcreSettings Settings(OcreSouls souls, IEnumerable<ArchmonsterRowViewModel>? chosen = null)
    {
        return new OcreSettings
        {
            Souls = souls,
            Monsters = [.. chosen?.Select(row => row.Target.MonsterId) ?? []],
            Copies = (int)(Copies ?? 1),
            Duplicates = Duplicates,
            UseBank = UsesBank,
        };
    }

    private bool CanPlayPicked()
    {
        return HasPicked && IsReady;
    }

    [RelayCommand(CanExecute = nameof(CanPlayPicked))]
    private void PlayPicked()
    {
        Play([.. _all.Where(row => row.IsPicked)]);
    }

    [RelayCommand(CanExecute = nameof(IsReady))]
    private void PlayMissing()
    {
        Play(Settings(IsGuardians ? OcreSouls.Guardians : OcreSouls.Archmonsters), Localizer[IsGuardians ? "ArchmonstersPlayGuardians" : "ArchmonstersPlayTour"]);
    }

    [RelayCommand(CanExecute = nameof(IsReady))]
    private void PlayAll()
    {
        Play(Settings(OcreSouls.Both), Localizer["ArchmonstersPlayAll"]);
    }

    private void Play(IReadOnlyList<ArchmonsterRowViewModel> rows)
    {
        if (IsReady && rows.Count > 0)
            Play(Settings(OcreSouls.Archmonsters, rows), rows.Count is 1 ? rows[0].Name : Localizer["Archmonsters"]);
    }

    private ActivityChoiceViewModel? Activity()
    {
        return _profiles.Activities.FirstOrDefault(choice => choice.Definition?.Id == OcreModule.ActivityId);
    }

    private void Play(OcreSettings settings, string name)
    {
        if (Character is not { } character || Activity() is not { Definition: { } definition } || _profiles.BehaviorOf(definition) is not { } behavior)
            return;

        // As the quests' tab: the given behavior with what is chosen as its values, a profile that is never written.
        character.Play(new ProfileAsset { Id = AssetLibrary.NewId(), Name = name, Behavior = behavior.Id, Values = ProfileForms.ValuesOf(behavior, definition.Settings.Write(settings)) }, definition);
        _toasts.Show(character.Error is { } error ? new Toast(error, Tone.Danger) : new Toast(Localizer.Format("QuestsStarted", character.Name, name), Tone.Success));
        ReadPlay();
    }

    [RelayCommand]
    private void MakeProfile()
    {
        if (Activity() is not { Definition: { } definition } activity)
            return;

        var picked = _all.Where(row => row.IsPicked).ToList();
        var name = Localizer[picked.Count > 0 ? "Archmonsters" : "ArchmonstersProfile"];
        var free = name;

        for (var number = 2; _profiles.IsTaken(free, null); number++)
            free = $"{name} {number}";

        _profiles.Create(free, activity, definition.Settings.Write(picked.Count > 0 ? Settings(OcreSouls.Archmonsters, picked) : Settings(OcreSouls.Both)));
    }
}
