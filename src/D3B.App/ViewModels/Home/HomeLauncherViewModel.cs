using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.App.Localization;
using D3B.Bot.Activities;
using D3B.Bot.Auctions;
using D3B.Bot.Crafting;
using D3B.Bot.Dungeons;
using D3B.Bot.Fighting;
using D3B.Bot.Harvesting;
using D3B.Bot.TreasureHunts;

namespace D3B.App.ViewModels.Home;

/// <summary>The home page's "What do you want to do?": an activity, a character, a profile, what to settle first, and one button to start (D675).</summary>
/// <remarks>
/// The check is reckoned off the UI's thread, as it may seek a way across the world, and shown at the refresh that finds it
/// done; it is made again every few seconds while the page shows, so that a key bought is seen.
/// </remarks>
internal sealed partial class HomeLauncherViewModel : ObservableObject
{
    private static readonly TimeSpan _checkEvery = TimeSpan.FromSeconds(5);

    private readonly Localizer _localizer;
    private readonly BotsViewModel _bots;
    private readonly ProfilesViewModel _profiles;
    private readonly TimeProvider _time;
    private Task<IReadOnlyList<DepartureNoteViewModel>>? _checking;
    private (BotViewModel Bot, ActivityChoiceViewModel Profile)? _checked;
    private DateTimeOffset _checkedAt;
    private CultureInfo? _culture;

    /// <summary>Gets the activities offered.</summary>
    public IReadOnlyList<HomeActivityViewModel> Activities { get; }

    /// <summary>Gets the characters connected, which the activity may run on.</summary>
    public ObservableCollection<BotViewModel> Characters { get; } = [];

    /// <summary>Gets what to settle before starting, the problems first.</summary>
    public ObservableCollection<DepartureNoteViewModel> Notes { get; } = [];

    /// <summary>Gets or sets what shows the quests' page.</summary>
    public Action? QuestsRequested { get; set; }

    /// <summary>Gets the activity being prepared, or <see langword="null"/>.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsOpen))]
    public partial HomeActivityViewModel? Activity { get; private set; }

    /// <summary>Gets or sets the character it starts on.</summary>
    [ObservableProperty]
    public partial BotViewModel? Character { get; set; }

    /// <summary>Gets the profiles that run the activity, the player's own first.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<ActivityChoiceViewModel> Choices { get; private set; } = [];

    /// <summary>Gets or sets the profile to start.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanEdit))]
    public partial ActivityChoiceViewModel? Profile { get; set; }

    /// <summary>Gets what the start button says.</summary>
    [ObservableProperty]
    public partial string StartText { get; private set; } = "";

    /// <summary>Gets why the activity cannot start, or an empty text.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRefusal))]
    public partial string Refusal { get; private set; } = "";

    /// <summary>Gets whether the activity can start.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StartCommand))]
    public partial bool CanStart { get; private set; }

    /// <summary>Gets whether an activity is being prepared.</summary>
    public bool IsOpen => Activity is not null;

    /// <summary>Gets whether something keeps the activity from starting.</summary>
    public bool HasRefusal => Refusal.Length > 0;

    /// <summary>Gets whether the profile chosen can be edited: one of the project's, not an activity's defaults.</summary>
    public bool CanEdit => Profile?.Profile is not null;

    /// <summary>Occurs once an activity was prepared from elsewhere on the page, so that the view shows it.</summary>
    public event Action? Prepared;

    /// <summary>Initializes a new instance of the <see cref="HomeLauncherViewModel"/> class.</summary>
    /// <param name="localizer">The app's texts.</param>
    /// <param name="bots">The characters.</param>
    /// <param name="profiles">The project's profiles.</param>
    /// <param name="time">The clock, or <see langword="null"/> for the system's.</param>
    public HomeLauncherViewModel(Localizer localizer, BotsViewModel bots, ProfilesViewModel profiles, TimeProvider? time = null)
    {
        _localizer = localizer;
        _bots = bots;
        _profiles = profiles;
        _time = time ?? TimeProvider.System;
        Activities =
        [
            new HomeActivityViewModel("HomeFight", FightingModule.ActivityId, Choose),
            new HomeActivityViewModel("HomeHarvest", HarvestingModule.ActivityId, Choose),
            new HomeActivityViewModel("HomeDungeons", DungeonsModule.ActivityId, Choose),
            new HomeActivityViewModel("HomeQuests", null, Choose),
            new HomeActivityViewModel("HomeHunts", HuntsModule.ActivityId, Choose),
            new HomeActivityViewModel("HomeSell", AuctionsModule.ActivityId, Choose),
            new HomeActivityViewModel("HomeBuy", AuctionsModule.BuyActivityId, Choose),
            new HomeActivityViewModel("HomeCraft", CraftingModule.ActivityId, Choose),
        ];
    }

    /// <summary>Reads the characters and their profiles again, and checks the one chosen when its time comes.</summary>
    public void Refresh()
    {
        if (!_localizer.Culture.Equals(_culture))
        {
            _culture = _localizer.Culture;
            _checked = null;

            foreach (var activity in Activities)
            {
                activity.Name = _localizer[activity.Key];
                activity.Detail = _localizer[activity.Key + "Detail"];
            }
        }

        var online = _bots.Items.Where(bot => bot.IsConnected).ToList();

        if (!online.SequenceEqual(Characters))
        {
            var chosen = Character;

            Characters.Clear();

            foreach (var bot in online)
                Characters.Add(bot);

            Character = online.Contains(chosen!) ? chosen : online.FirstOrDefault(bot => bot.IsChosen) ?? online.FirstOrDefault();
        }

        if (Activity is null)
            return;

        RefreshChoices();
        RefreshNotes();

        Refusal = Character is null ? _localizer["HomeNobody"]
            : Character.IsActivityRunning ? _localizer.Format("HomeBusy", Character.Name, Character.ActivityName)
            : Profile is null ? _localizer["HomeNoProfile"]
            : Character.Error ?? "";
        CanStart = Character is { IsActivityRunning: false } && Profile is not null;
        StartText = Character is null ? _localizer["HomeStart"] : _localizer.Format("HomeStartOn", Character.Name);
    }

    /// <summary>Prepares a profile or an activity as if it was chosen here: it is checked, then started by hand (D762).</summary>
    /// <param name="character">Who would play it, or <see langword="null"/> for the one chosen.</param>
    /// <param name="activityId">The activity.</param>
    /// <param name="profileId">The profile, or <see langword="null"/> for the activity's defaults.</param>
    /// <returns>Whether the page offers that activity.</returns>
    public bool Prepare(BotViewModel? character, string? activityId, string? profileId)
    {
        if (activityId is null || Activities.FirstOrDefault(each => each.ActivityId == activityId) is not { } activity)
            return false;

        if (Activity != activity)
            Choose(activity);

        if (character is not null)
            Character = character;

        RefreshChoices();
        Profile = Choices.FirstOrDefault(choice => choice.Profile?.Id == profileId) ?? Profile;
        Refresh();
        Prepared?.Invoke();

        return true;
    }

    private void RefreshChoices()
    {
        // An activity's defaults are offered when they hold by themselves: a dungeon to choose has none.
        IReadOnlyList<ActivityChoiceViewModel> wanted =
        [
            .. (Character?.Activities ?? [])
                .Where(choice => choice.Definition is { } definition && definition.Id == Activity!.ActivityId && (choice.Profile is not null || definition.Settings.Check(definition.Settings.CreateDefault(), _profiles.Game).Count is 0))
                .OrderBy(choice => choice.Profile is null ? 2 : choice.Profile.IsGiven ? 1 : 0),
        ];

        if (wanted.SequenceEqual(Choices))
            return;

        var chosen = Profile;

        Choices = wanted;
        Profile = wanted.FirstOrDefault(choice => chosen is not null && choice.Profile?.Id == chosen.Profile?.Id && choice.Definition?.Id == chosen.Definition?.Id)
            ?? wanted.FirstOrDefault(choice => ReferenceEquals(choice, Character?.SelectedActivity))
            ?? (wanted.Count > 0 ? wanted[0] : null);
    }

    private void RefreshNotes()
    {
        if (_checking is { IsCompleted: true } over)
        {
            _checking = null;

            // A check that threw says nothing: it never keeps an activity from starting.
            if (over.IsCompletedSuccessfully && !Notes.SequenceEqual(over.Result))
            {
                Notes.Clear();

                foreach (var note in over.Result)
                    Notes.Add(note);
            }
        }

        if (Character is not { } character || Profile is not { } profile)
        {
            Notes.Clear();
            _checked = null;

            return;
        }

        var now = _time.GetUtcNow();
        var same = _checked is { } last && last.Bot == character && last.Profile == profile;

        if (_checking is not null || (same && now - _checkedAt < _checkEvery))
            return;

        if (!same)
            Notes.Clear();

        _checked = (character, profile);
        _checkedAt = now;
        _checking = Task.Run(() => character.CheckDeparture(profile));
    }

    private void Choose(HomeActivityViewModel activity)
    {
        if (activity.ActivityId is null)
        {
            QuestsRequested?.Invoke();

            return;
        }

        Activity = Activity == activity ? null : activity;

        foreach (var each in Activities)
            each.IsSelected = each == Activity;

        Profile = null;
        Choices = [];
        Refresh();
    }

    [RelayCommand(CanExecute = nameof(CanStart))]
    private void Start()
    {
        if (Character is not { } character || Profile is not { } profile)
            return;

        character.Start(profile);
        Refresh();
    }

    [RelayCommand]
    private void Edit()
    {
        if (Profile?.Profile is { } profile)
            _profiles.Find(profile.Id)?.Edit();
    }

    [RelayCommand]
    private void New()
    {
        if (Activity is not { } activity || _profiles.Activities.FirstOrDefault(choice => choice.Definition?.Id == activity.ActivityId) is not { } choice)
            return;

        var name = activity.Name;

        for (var number = 2; _profiles.IsTaken(name, null); number++)
            name = $"{activity.Name} {number}";

        _profiles.Create(name, choice, HabitsOf(choice.Definition!));
    }

    // What is settled once, the bank, the care, the zaaps, follows from the profile chosen to the new one: every setting that
    // is not in view. What to do and where start afresh.
    private string? HabitsOf(ActivityDefinition definition)
    {
        if (Profile?.Profile is not { } profile || _profiles.FormOf(profile) is not ({ } activity, var written) || activity.Id != definition.Id || definition.Settings.Read(written).Settings is not { } from)
            return null;

        var made = definition.Settings.CreateDefault()!;

        foreach (var setting in definition.Settings.All.Where(setting => setting.IsAdvanced))
            setting.SetValue(made, setting.GetValue(from));

        return definition.Settings.Write(made);
    }
}
