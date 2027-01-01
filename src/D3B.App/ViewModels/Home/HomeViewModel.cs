using System.Collections.ObjectModel;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.App.Controls;
using D3B.App.Localization;
using D3B.App.ViewModels.Assets;
using D3B.App.ViewModels.Characters;
using D3B.App.ViewModels.Events;
using D3B.App.ViewModels.MyProfiles;
using D3B.App.ViewModels.Statistics;
using D3B.App.ViewModels.Studio;
using D3B.App.ViewModels.World;
using D3B.Bot.Auctions;
using D3B.Bot.Characters;
using D3B.Bot.Crafting;
using D3B.Studio.Assets;

namespace D3B.App.ViewModels.Home;

/// <summary>The home page, the studio's first tab: the characters' cards, what starts an activity, the last sessions, and for the advanced tools what makes a route or a zone and the assets changed last (D406, D514, D675).</summary>
/// <remarks>
/// <para>
/// The world is not the first thing the studio shows: it appears once a route or a zone is selected (D406). What a person
/// finds here is where to start, so the rows are the characters' and the assets' own and open them where they are
/// edited. The lists are read every 250 ms with the rest of the window and replaced only when they differ, so that a
/// row being pressed stays.
/// </para>
/// <para>An asset's time is its file's: read again when the project's version moves, not at each refresh.</para>
/// </remarks>
internal sealed partial class HomeViewModel : ObservableObject
{
    private const int RecentCount = 6;
    private const int LastProfiles = 5;

    private readonly Localizer _localizer;
    private readonly CharactersViewModel _characters;
    private readonly Func<AssetLibrary?> _library;
    private readonly Action<string> _open;
    private readonly TimeProvider _time;
    private List<(Asset Asset, DateTimeOffset Changed)> _stamped = [];
    private AssetLibrary? _read;
    private int _version = -1;
    private string? _charactersSignature;
    private string? _recentsSignature;
    private string? _profilesSignature;

    /// <summary>Gets the characters, online first.</summary>
    public ObservableCollection<HomeCharacterViewModel> Characters { get; } = [];

    /// <summary>Gets the project's assets changed last, the newest first.</summary>
    public ObservableCollection<HomeRecentViewModel> Recents { get; } = [];

    /// <summary>Gets what starts an activity: "What do you want to do?" (D675).</summary>
    public required HomeLauncherViewModel Launcher { get; init; }

    /// <summary>Gets the statistics, whose last sessions the page shows (D675).</summary>
    public required StatisticsViewModel Statistics { get; init; }

    /// <summary>Gets whether D3B is ready (D761).</summary>
    public required DiagnosisViewModel Diagnosis { get; init; }

    /// <summary>Gets what there is to do today (D828).</summary>
    public required DailyViewModel Daily { get; init; }

    /// <summary>Gets what happened, whose problems the page shows (D761).</summary>
    public required EventsViewModel Events { get; init; }

    /// <summary>Gets the project's profiles.</summary>
    public required ProfilesViewModel Library { get; init; }

    /// <summary>Gets the profiles marked with a star.</summary>
    public required FavoriteProfiles Favorites { get; init; }

    /// <summary>Gets the stop planned for every character.</summary>
    public required ScheduledStopViewModel Stop { get; init; }

    /// <summary>Gets the favourite profiles, then the last used (D762).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasProfiles))]
    public partial IReadOnlyList<HomeProfileViewModel> Profiles { get; private set; } = [];

    /// <summary>Gets whether a profile is offered.</summary>
    public bool HasProfiles => Profiles.Count > 0;

    /// <summary>Gets the notice that the game sessions are recorded, or <see langword="null"/> when there is none to give.</summary>
    public CapturesNoticeViewModel? Notice { get; init; }

    /// <summary>Gets or sets what shows the home page, once it is ready to start what spends.</summary>
    public Action? Shown { get; set; }

    /// <summary>Gets or sets what makes a profile: a dialog asks its name and activity.</summary>
    public Action? ProfileRequested { get; set; }

    /// <summary>Gets or sets what makes a route and shows it on the world's map.</summary>
    public Func<Task>? RouteRequested { get; set; }

    /// <summary>Gets or sets what makes a zone and shows it on the world's map.</summary>
    public Func<Task>? ZoneRequested { get; set; }

    /// <summary>Gets whether any character is listed.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoCharacters))]
    public partial bool HasCharacters { get; private set; }

    /// <summary>Gets whether any asset is listed.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoRecents))]
    public partial bool HasRecents { get; private set; }

    /// <summary>Gets whether no character is listed.</summary>
    public bool HasNoCharacters => !HasCharacters;

    /// <summary>Gets whether no asset is listed.</summary>
    public bool HasNoRecents => !HasRecents;

    /// <summary>Initializes a new instance of the <see cref="HomeViewModel"/> class.</summary>
    /// <param name="localizer">The app's texts.</param>
    /// <param name="characters">The characters, online and not.</param>
    /// <param name="library">The project's assets while the host runs, else <see langword="null"/>.</param>
    /// <param name="open">Opens an asset in the editor that edits it.</param>
    /// <param name="time">The clock the times are said against, or <see langword="null"/> for the system's.</param>
    public HomeViewModel(Localizer localizer, CharactersViewModel characters, Func<AssetLibrary?> library, Action<string> open, TimeProvider? time = null)
    {
        _localizer = localizer;
        _characters = characters;
        _library = library;
        _open = open;
        _time = time ?? TimeProvider.System;
    }

    /// <summary>Reads the characters and the assets again, and changes the lists where they differ.</summary>
    public void Refresh()
    {
        Notice?.Refresh();
        Launcher.Refresh();
        RefreshCharacters();
        RefreshProfiles();
        RefreshRecents();
    }

    [RelayCommand]
    private void NewProfile()
    {
        ProfileRequested?.Invoke();
    }

    [RelayCommand]
    private async Task NewRoute()
    {
        if (RouteRequested is { } request)
            await request().ConfigureAwait(true);
    }

    [RelayCommand]
    private async Task NewZone()
    {
        if (ZoneRequested is { } request)
            await request().ConfigureAwait(true);
    }


    private void RefreshProfiles()
    {
        var offered = Library.Items.Where(profile => Favorites.Contains(profile.Id)).ToList();

        offered.AddRange(Statistics.LastTitles.Select(title => Library.Items.FirstOrDefault(profile => profile.Name == title)).OfType<ProfileViewModel>().Except(offered).Take(LastProfiles));

        var signature = string.Join('\n', offered.Select(profile => $"{profile.Id}|{profile.Name}|{profile.ActivityName}|{Favorites.Contains(profile.Id)}"));

        if (signature == _profilesSignature)
            return;

        _profilesSignature = signature;
        Profiles = [.. offered.Select(profile => new HomeProfileViewModel(profile.Id, profile.Name, Looks.OfActivity(profile.SavedActivity?.Definition?.Id), Favorites.Contains(profile.Id), new RelayCommand(() => Prepare(profile))))];
    }

    // A list of steps is no activity of the page: its own page starts it.
    private void Prepare(ProfileViewModel profile)
    {
        if (!Launcher.Prepare(null, profile.SavedActivity?.Definition?.Id, profile.Id))
            _open(profile.Id);
    }

    /// <summary>Finds how to start a character's activity again: asked of the page of the events, never done by itself (D771).</summary>
    /// <param name="character">The character.</param>
    /// <param name="name">The profile's or the activity's name.</param>
    /// <returns>What starts it; <see langword="null"/> while the character is out of the game, plays already, or no longer has it.</returns>
    public Action? ReplayOf(CharacterKey character, string name)
    {
        return _characters.Online.FirstOrDefault(online => online.Bot.Key == character) is { IsActivityRunning: false } bot && ChoiceOf(bot, name) is { } choice
            ? () => PlayAgain(bot, choice)
            : null;
    }

    private static ActivityChoiceViewModel? ChoiceOf(BotViewModel bot, string? name)
    {
        return bot.Activities.FirstOrDefault(choice => choice.Name == name && (choice.Definition is not null || choice.Profile is not null));
    }

    // What spends is checked first and started by hand; the rest starts at once, as its own button does.
    private void PlayAgain(BotViewModel bot, ActivityChoiceViewModel choice)
    {
        if (choice.Definition?.Id is AuctionsModule.BuyActivityId or CraftingModule.ActivityId && Launcher.Prepare(bot, choice.Definition.Id, choice.Profile?.Id))
        {
            Shown?.Invoke();

            return;
        }

        _characters.RunBlock?.Drive(bot.Bot.Key);
        bot.Start(choice);
    }

    private void RefreshCharacters()
    {
        var wanted = new List<HomeCharacterViewModel>();

        foreach (var bot in _characters.Online)
        {
            var (state, canPlay, tip) = RunBlockViewModel.Read(bot, _localizer);
            var last = Statistics.LastOf.GetValueOrDefault(bot.Bot.Key);
            var running = bot.IsActivityRunning;
            var again = !running && last is not null ? ChoiceOf(bot, last.Title) : null;
            var profile = Library.Items.FirstOrDefault(item => item.Name == (running ? bot.ActivityName : bot.SelectedActivity?.Name));

            wanted.Add(new HomeCharacterViewModel(_characters, bot.Bot.Key)
            {
                Profile = bot.SelectedActivity?.Name ?? _localizer["NoProfile"],
                IsPlaying = state is RunState.Playing,
                CanPlay = canPlay,
                PlayTip = state is RunState.Playing ? _localizer["RunPause"] : tip,
                Name = bot.Name,
                Initials = bot.Initials,
                Detail = running && bot.ActivityDoing.Length > 0 ? bot.ActivityDoing : bot.Step.Length > 0 ? bot.Step : bot.CardActivity,
                CanStop = running,
                Figures = running && last is { IsLive: true } ? last.Figures : "",
                Worth = running && last is { IsLive: true } ? last.Worth : "",
                Problem = bot.Error is { Length: > 0 } error ? error : bot.ActivityProblem.Length > 0 ? bot.ActivityProblem : running || last is not { IsFailed: true } ? "" : last.Reason,
                Progress = running ? bot.ProgressText : "",
                ProgressPercent = running ? bot.ProgressPercent : 0,
                More = string.Join(" · ", new[] { bot.HasLoad ? _localizer.Format("HomePods", bot.LoadPercentText) : "", running && Stop.IsPlanned ? Stop.Text : "" }.Where(said => said.Length > 0)),
                Again = again is null ? null : new RelayCommand(() => PlayAgain(bot, again)),
                AgainText = again is null ? "" : _localizer.Format("HomeAgain", again.Name),
                OpenProfile = profile is null ? null : new RelayCommand(() => _open(profile.Id)),
                Explain = new RelayCommand(() => Events.Explain(bot.Bot.Key)),
                Head = bot.Head,
                PortraitColor = bot.PortraitColor,
                StateBrush = OutlinerViewModel.StateOf(bot.PlayState),
            });
        }

        foreach (var line in _characters.Offline)
        {
            wanted.Add(new HomeCharacterViewModel(_characters, line.Key)
            {
                Name = line.Name,
                Initials = line.Initials,
                Detail = line.LastPlayed,
                Head = line.Head,
                PortraitColor = line.PortraitColor,
                IsDimmed = true,
            });
        }

        var signature = string.Join('\n', wanted.Select(row => string.Join('|', row.Key, row.Name, row.Detail, row.Head is not null, row.IsDimmed, (row.StateBrush as ISolidColorBrush)?.Color, row.Profile, row.IsPlaying, row.CanPlay, row.PlayTip, row.CanStop, row.Figures, row.Worth, row.Problem, row.Progress, row.ProgressPercent, row.More, row.AgainText, row.CanOpenProfile)));

        if (signature == _charactersSignature)
            return;

        _charactersSignature = signature;
        Characters.Clear();

        foreach (var row in wanted)
            Characters.Add(row);

        HasCharacters = Characters.Count > 0;
    }

    private void RefreshRecents()
    {
        // The host stopped or did not start: the assets last read stay.
        if (_library() is not { } library)
            return;

        if (!ReferenceEquals(library, _read) || library.Version != _version)
        {
            _read = library;
            _version = library.Version;
            _stamped = [.. library.Assets
                .Where(asset => !asset.IsGiven && library.FileOf(asset) is not null)
                .Select(asset => (Asset: asset, Changed: new DateTimeOffset(File.GetLastWriteTimeUtc(library.FileOf(asset)!), TimeSpan.Zero)))
                .OrderByDescending(stamped => stamped.Changed)
                .ThenBy(stamped => stamped.Asset.Name, StringComparer.CurrentCultureIgnoreCase)
                .Take(RecentCount)];
            _recentsSignature = null;
        }

        var now = _time.GetUtcNow();
        var wanted = _stamped.Select(stamped => new HomeRecentViewModel(stamped.Asset.Id, _open)
        {
            Name = stamped.Asset.Name,
            Kind = _localizer["AssetKind" + stamped.Asset.Kind],
            Icon = AssetKinds.IconOf(stamped.Asset.Kind),
            KindBrush = new ImmutableSolidColorBrush(AssetKinds.ColorOf(stamped.Asset.Kind)),
            KindTint = new ImmutableSolidColorBrush(AssetKinds.TintOf(stamped.Asset.Kind)),
            When = Ago.Of(_localizer, "Ago", stamped.Changed, now),
        }).ToList();
        var signature = string.Join('\n', wanted.Select(row => string.Join('|', row.Id, row.Name, row.Kind, row.When)));

        if (signature == _recentsSignature)
            return;

        _recentsSignature = signature;
        Recents.Clear();

        foreach (var row in wanted)
            Recents.Add(row);

        HasRecents = Recents.Count > 0;
    }
}
