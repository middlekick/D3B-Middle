using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.App.Controls;
using D3B.App.Localization;
using D3B.App.ViewModels.Assets;
using D3B.App.ViewModels.Quests;
using D3B.Bot.Prices;
using D3B.Bot.Auctions;
using D3B.Bot.Dungeons;
using D3B.Bot.Fighting;
using D3B.Bot.Harvesting;
using D3B.Bot.TreasureHunts;
using D3B.Storage.Runs;
using D3B.Studio.Assets;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.App.ViewModels.MyProfiles;

/// <summary>The page of the profiles: a card each, by activity or by folder, with what it brought, started in one click (D688).</summary>
/// <remarks>The library's tree keeps the routes, the zones and the lists of steps: this page shows the profiles alone, which is what most look for.</remarks>
internal sealed partial class MyProfilesViewModel : ObservableObject
{
    private readonly ProfilesViewModel _profiles;
    private readonly AssetsViewModel _library;
    private readonly BotsViewModel _bots;
    private readonly Action<string> _open;
    private readonly Action<BotViewModel> _choose;
    private RunBook? _runs;
    private PriceBook? _prices;
    private TimeProvider _time = TimeProvider.System;
    private string _shown = "";

    /// <summary>Gets the app's texts.</summary>
    public Localizer Localizer { get; }

    /// <summary>Gets the characters connected, which a profile may start on.</summary>
    public ObservableCollection<QuestCharacterViewModel> Characters { get; } = [];

    /// <summary>Gets the player's profiles, by activity or by folder.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FindsNothing))]
    public partial IReadOnlyList<MyProfileGroupViewModel> Groups { get; private set; } = [];

    /// <summary>Gets the profiles given with D3B, to start one's own from.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasGiven))]
    public partial IReadOnlyList<MyProfileViewModel> Given { get; private set; } = [];

    /// <summary>Gets or sets the text the profiles are searched by.</summary>
    [ObservableProperty]
    public partial string Filter { get; set; } = "";

    /// <summary>Gets or sets the name of the folder being made.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(MakeFolderCommand))]
    public partial string FolderName { get; set; } = "";

    /// <summary>Gets the character a profile starts on, if one is connected.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCharacter))]
    public partial BotViewModel? Character { get; private set; }

    /// <summary>Gets whether the player has no profile yet.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FindsNothing))]
    public partial bool IsEmpty { get; private set; }

    /// <summary>Gets whether the profiles show by folder rather than by activity.</summary>
    public bool IsByFolder => !_library.IsByKind;

    /// <summary>Gets whether the profiles show by activity.</summary>
    public bool IsByActivity => _library.IsByKind;

    /// <summary>Gets whether a character is connected.</summary>
    public bool HasCharacter => Character is not null;

    /// <summary>Gets whether some profiles are given with D3B.</summary>
    public bool HasGiven => Given.Count > 0;

    /// <summary>Gets whether the search leaves nothing.</summary>
    public bool FindsNothing => !IsEmpty && Groups.Count is 0;

    /// <summary>Initializes a new instance of the <see cref="MyProfilesViewModel"/> class.</summary>
    /// <param name="localizer">The app's texts.</param>
    /// <param name="profiles">The profiles and their editors.</param>
    /// <param name="library">The library, which moves them and remembers how they are grouped.</param>
    /// <param name="bots">The characters.</param>
    /// <param name="open">Opens a profile's settings.</param>
    /// <param name="choose">Chooses the character the profiles start on.</param>
    public MyProfilesViewModel(Localizer localizer, ProfilesViewModel profiles, AssetsViewModel library, BotsViewModel bots, Action<string> open, Action<BotViewModel> choose)
    {
        Localizer = localizer;
        _profiles = profiles;
        _library = library;
        _bots = bots;
        _open = open;
        _choose = choose;
    }

    /// <summary>Reads the profiles again, once they, their sessions, the characters or what is asked changed.</summary>
    /// <param name="services">The host's services, once it runs.</param>
    public void Refresh(IServiceProvider? services)
    {
        if (services is not null && _runs is null)
        {
            _runs = services.GetService<RunBook>();
            _prices = services.GetService<PriceBook>();
            _time = services.GetService<TimeProvider>() ?? TimeProvider.System;
        }

        ReadCharacters();

        if (_profiles.Assets is not { } assets)
            return;

        var running = _bots.Items.Where(bot => bot.IsActivityRunning).ToList();
        var shown = string.Join('|', assets.Version, _runs?.Version, Localizer.Culture.Name, Filter, IsByFolder, Character?.Name, Character?.IsActivityRunning, _prices?.Prices.Count, string.Join(',', running.Select(bot => bot.Name + bot.ActivityName)));

        if (shown == _shown)
            return;

        _shown = shown;
        Build(assets, running);
    }

    private static string IconOf(string? activity)
    {
        return activity switch
        {
            FightingModule.ActivityId => "General.Locate",
            HarvestingModule.ActivityId => "Toolwindows.Hierarchy",
            DungeonsModule.ActivityId => "General.Locked",
            HuntsModule.ActivityId => "General.Pin",
            AuctionsModule.ActivityId => "Nodes.Tag",
            _ => "General.ListFiles",
        };
    }

    private void ReadCharacters()
    {
        var online = _bots.Items.Where(bot => bot.IsConnected).ToList();
        var character = _profiles.Target();

        if (character == Character && online.SequenceEqual(Characters.Select(row => row.Bot)))
            return;

        Character = character;
        Characters.Clear();

        foreach (var bot in online)
            Characters.Add(new QuestCharacterViewModel(bot, bot == character, _choose));
    }

    private void Build(AssetLibrary assets, List<BotViewModel> running)
    {
        var cards = new List<(MyProfileViewModel Card, string Folder, string Activity, DateTimeOffset Last)>();
        var sessions = (_runs?.Runs ?? []).ToLookup(run => run.Title ?? "", StringComparer.Ordinal);
        var folders = _library.AllFolderPaths;

        foreach (var profile in _profiles.Items)
        {
            if (Filter.Length > 0 && !profile.Name.Contains(Filter, StringComparison.CurrentCultureIgnoreCase) && !profile.ActivityName.Contains(Filter, StringComparison.CurrentCultureIgnoreCase))
                continue;

            var asset = assets.Find(profile.Id);
            var folder = AssetPaths.ParentOf(asset?.Path ?? "");
            var runs = sessions[profile.Name].ToList();

            cards.Add((CardOf(profile, folder, folders, runs, running), folder, profile.ActivityName, runs.Count > 0 ? runs.Max(run => run.StartedAt) : default));
        }

        var mine = cards.Where(card => !card.Card.IsGiven).OrderByDescending(card => card.Last).ThenBy(card => card.Card.Name, StringComparer.CurrentCultureIgnoreCase).ToList();

        IsEmpty = !_profiles.Items.Any(profile => !profile.IsGiven);
        Given = [.. cards.Where(card => card.Card.IsGiven).Select(card => card.Card)];

        if (IsByActivity)
        {
            Groups = [.. mine.GroupBy(card => card.Activity).OrderByDescending(group => group.Max(card => card.Last)).ThenBy(group => group.Key, StringComparer.CurrentCultureIgnoreCase).Select(group => new MyProfileGroupViewModel(group.Key, [.. group.Select(card => card.Card)]))];

            return;
        }

        var groups = new List<MyProfileGroupViewModel>();

        foreach (var folder in folders.Order(StringComparer.CurrentCultureIgnoreCase))
        {
            List<MyProfileViewModel> held = [.. mine.Where(card => card.Folder == folder).Select(card => card.Card)];
            var isBare = assets.AssetsIn(folder).Count is 0 && !folders.Any(other => other.StartsWith(folder + "/", StringComparison.OrdinalIgnoreCase));

            // A folder of routes alone is the library's; one still empty waits for profiles.
            if (held.Count > 0 || (isBare && Filter.Length is 0))
                groups.Add(new MyProfileGroupViewModel(folder, held, isBare ? new AsyncRelayCommand(() => RemoveFolderAsync(folder)) : null));
        }

        List<MyProfileViewModel> loose = [.. mine.Where(card => card.Folder.Length is 0).Select(card => card.Card)];

        if (loose.Count > 0)
            groups.Add(new MyProfileGroupViewModel(Localizer["MyProfilesLoose"], loose));

        Groups = groups;
    }

    private MyProfileViewModel CardOf(ProfileViewModel profile, string folder, IReadOnlyList<string> folders, List<RunRecord> runs, List<BotViewModel> running)
    {
        var culture = Localizer.Culture;
        var players = running.Where(bot => bot.ActivityName == profile.Name).ToList();
        var time = TimeSpan.FromTicks(runs.Sum(run => Math.Max(0, ((run.EndedAt ?? run.LastAt) - run.StartedAt).Ticks)));
        var kamas = runs.Sum(run => run.Kamas + run.Items.Sum(item => item.Value * (_prices?.Prices.GetValueOrDefault(item.Key) ?? 0)));
        var last = runs.Count > 0 ? runs.Max(run => run.StartedAt).ToOffset(_time.GetLocalNow().Offset) : default;

        List<MyProfileFolderViewModel> targets = [.. folders.Where(other => other != folder).Order(StringComparer.CurrentCultureIgnoreCase).Select(other => new MyProfileFolderViewModel(other, new AsyncRelayCommand(() => _library.MoveAsync([profile.Id], other))))];

        if (folder.Length > 0)
            targets.Insert(0, new MyProfileFolderViewModel(Localizer["MyProfilesLoose"], new AsyncRelayCommand(() => _library.MoveAsync([profile.Id], ""))));

        return new MyProfileViewModel
        {
            Profile = profile,
            Name = profile.Name,
            Detail = IsByActivity ? folder : profile.ActivityName,
            Icon = IconOf(profile.SavedActivity?.Definition?.Id),
            Rate = kamas > 0 && time >= TimeSpan.FromMinutes(1) ? Localizer.Format("PricesPerHour", Math.Round(kamas / time.TotalHours).ToString("N0", culture)) : "",
            Played = runs.Count is 0 ? Localizer["MyProfilesNever"] : Localizer.Plural("StatisticsSessionCount", runs.Count) + " · " + last.ToString("d MMM", culture),
            Running = players.Count > 0 ? Localizer.Format("MyProfilesRunning", string.Join(", ", players.Select(bot => bot.Name))) : "",
            Review = profile.Review ?? "",
            Folders = profile.IsGiven ? [] : targets,
            Start = new RelayCommand(() => _profiles.Target()?.Start(profile.Id), () => Character is { IsActivityRunning: false } && !profile.NeedsReview),
            Stop = new RelayCommand(() =>
            {
                foreach (var bot in players)
                    bot.Bot.Activity?.Stop();
            }),
            Open = profile.IsGiven ? new AsyncRelayCommand(profile.CopyToProjectAsync) : new RelayCommand(() => _open(profile.Id)),
        };
    }

    private async Task RemoveFolderAsync(string folder)
    {
        // Looked at again: something may have come in since the page was drawn.
        if (_profiles.Assets is { } assets && assets.AssetsIn(folder).Count is 0)
            await WriteAsync(() => assets.DeleteFolderAsync(folder, CancellationToken.None)).ConfigureAwait(true);
    }

    private async Task WriteAsync(Func<Task> write)
    {
        try
        {
            await write().ConfigureAwait(true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
        {
            _profiles.Toasts.Show(new Toast(Localizer.Format("SaveFailed", exception.GetBaseException().Message), Tone.Danger));
        }

        Refresh(null);
    }

    private bool CanMakeFolder()
    {
        return AssetLibrary.NameProblem(FolderName) is null;
    }

    [RelayCommand(CanExecute = nameof(CanMakeFolder))]
    private async Task MakeFolderAsync()
    {
        if (_profiles.Assets is not { } assets)
            return;

        var name = FolderName.Trim();

        FolderName = "";

        if (!IsByFolder)
            Group(true);

        await WriteAsync(() => assets.CreateFolderAsync(name, CancellationToken.None)).ConfigureAwait(true);
    }

    [RelayCommand]
    private void Group(bool byFolder)
    {
        if (byFolder != IsByFolder)
            _library.ToggleByKind();

        OnPropertyChanged(nameof(IsByFolder));
        OnPropertyChanged(nameof(IsByActivity));
        Refresh(null);
    }

    [RelayCommand]
    private void New()
    {
        _profiles.NewIn("");
    }

    partial void OnFilterChanged(string value)
    {
        Refresh(null);
    }
}
