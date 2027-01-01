using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.App.Controls;
using D3B.App.Hosting;
using D3B.App.Localization;
using D3B.App.ViewModels.Characters;
using D3B.Bot.Activities;
using D3B.Bot.Characters;
using D3B.Bot.Groups;
using D3B.Bot.Prices;
using D3B.Bot.Runtime;
using D3B.Data;
using D3B.Data.Texts;
using D3B.Data.World;
using D3B.Storage.Accounts;
using D3B.Storage.Runs;
using D3B.Studio.Assets;
using D3B.Studio.Behaviors;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.App.ViewModels.Teams;

/// <summary>The teams: who is in each, whether it is ready, who holds it back, and what each composition brings (D799 to D802).</summary>
/// <remarks>A team starts what D437 made: its leader's profile, and the "Follow" activity of each other member. Each account is launched and connected by its owner.</remarks>
internal sealed partial class TeamsViewModel : ObservableObject
{
    private const int MostResults = 12;

    private readonly BotsViewModel _bots;
    private readonly ProfilesViewModel _profiles;
    private readonly Toasts _toasts;
    private readonly AppPreferences? _preferences;
    private readonly List<TeamChoice> _teams;
    private IServiceProvider? _services;
    private AccountBook? _accounts;
    private RunBook? _runs;
    private PriceBook? _prices;
    private GameTables? _tables;
    private GameTexts? _texts;
    private TimeProvider _time = TimeProvider.System;
    private GameTextFormatter? _says;
    private string? _chosen;
    private bool _isReading;
    private object? _pickedFrom;
    private object? _resultsFrom;
    private (string? Profile, int Version, BotActivity? Activity, object? Settings) _played;

    /// <summary>Gets the app's texts.</summary>
    public Localizer Localizer { get; }

    /// <summary>Gets the teams.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNone), nameof(HasTeam))]
    public partial IReadOnlyList<TeamPickViewModel> Teams { get; private set; } = [];

    /// <summary>Gets or sets the name of the team shown.</summary>
    [ObservableProperty]
    public partial string Name { get; set; } = "";

    /// <summary>Gets its members, the leader first.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<TeamMemberViewModel> Members { get; private set; } = [];

    /// <summary>Gets the characters that may join it.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanAdd))]
    public partial IReadOnlyList<TeamPickViewModel> Others { get; private set; } = [];

    /// <summary>Gets the profiles its leader may play.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<TeamPickViewModel> Profiles { get; private set; } = [];

    /// <summary>Gets the profile chosen.</summary>
    [ObservableProperty]
    public partial string ProfileName { get; private set; } = "";

    /// <summary>Gets what it may do without a member.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<TeamPickViewModel> Rules { get; private set; } = [];

    /// <summary>Gets the rule chosen.</summary>
    [ObservableProperty]
    public partial string RuleName { get; private set; } = "";

    /// <summary>Gets what keeps it from leaving, or whom its leader waits for, why and since when.</summary>
    [ObservableProperty]
    public partial string Blocked { get; private set; } = "";

    /// <summary>Gets what the button that starts it says.</summary>
    [ObservableProperty]
    public partial string LaunchText { get; private set; } = "";

    /// <summary>Gets whether it can start, or a member join it.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(LaunchCommand))]
    public partial bool CanLaunch { get; private set; }

    /// <summary>Gets whether a member plays for it.</summary>
    [ObservableProperty]
    public partial bool IsPlaying { get; private set; }

    /// <summary>Gets whether its leader is paused.</summary>
    [ObservableProperty]
    public partial bool IsPaused { get; private set; }

    /// <summary>Gets what each composition brought.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasResults))]
    public partial IReadOnlyList<TeamResultViewModel> Results { get; private set; } = [];

    /// <summary>Gets whether no team was made.</summary>
    public bool HasNone => _teams.Count is 0;

    /// <summary>Gets whether a team shows.</summary>
    public bool HasTeam => _teams.Count > 0;

    /// <summary>Gets whether a character may join.</summary>
    public bool CanAdd => Others.Count > 0;

    /// <summary>Gets whether teams played.</summary>
    public bool HasResults => Results.Count > 0;

    private TeamChoice? Team => _teams.Find(team => team.Id == _chosen) ?? (_teams.Count > 0 ? _teams[0] : null);

    /// <summary>Initializes a new instance of the <see cref="TeamsViewModel"/> class.</summary>
    /// <param name="localizer">The app's texts.</param>
    /// <param name="bots">The characters.</param>
    /// <param name="profiles">The profiles and the activities.</param>
    /// <param name="toasts">What is said in passing.</param>
    /// <param name="preferences">Where the teams are kept.</param>
    public TeamsViewModel(Localizer localizer, BotsViewModel bots, ProfilesViewModel profiles, Toasts toasts, AppPreferences? preferences = null)
    {
        Localizer = localizer;
        _bots = bots;
        _profiles = profiles;
        _toasts = toasts;
        _preferences = preferences;
        _teams = [.. preferences?.Teams ?? []];
    }

    /// <summary>Reads the team shown, how its members stand and what the compositions brought.</summary>
    /// <param name="services">The host's services, once it runs.</param>
    public void Refresh(IServiceProvider? services)
    {
        if (services is not null && _services is null)
        {
            _services = services;
            _accounts = services.GetService<AccountBook>();
            _runs = services.GetService<RunBook>();
            _prices = services.GetService<PriceBook>();
            _time = services.GetService<TimeProvider>() ?? TimeProvider.System;
            _tables = services.GetService<GameTables>();
            _texts = services.GetService<GameTexts>();
            _says = new GameTextFormatter(Localizer, services.GetService<GameWorld>(), _texts, _tables);
        }

        var team = Team;

        ReadPicks(team);
        ReadResults();

        if (team is null)
        {
            (Members, Blocked, CanLaunch, IsPlaying, IsPaused) = ([], "", false, false, false);

            return;
        }

        ReadMembers(team);
    }

    private static IEnumerable<string> IdsOf(TeamChoice team)
    {
        return team.Leader is { } leader ? [leader, .. team.Followers] : team.Followers;
    }

    private BotViewModel? BotOf(string? id)
    {
        return CharacterKey.TryParseId(id ?? "", out var key) ? _bots.Items.FirstOrDefault(bot => bot.Bot.Key == key) : null;
    }

    private string NameOf(string id)
    {
        return BotOf(id)?.Name is { Length: > 0 } name ? name
            : CharacterKey.TryParseId(id, out var key) && _accounts?.Find(key)?.Name is { Length: > 0 } known ? known
            : Localizer["TeamUnknown"];
    }

    private void ReadPicks(TeamChoice? team)
    {
        var from = (team, string.Join('|', _teams.Select(one => one.Id + one.Name)), _accounts?.Version, string.Join('|', _bots.Items.Select(bot => bot.Name)), _profiles.Assets?.Version, Localizer.Culture);

        if (from.Equals(_pickedFrom))
            return;

        _pickedFrom = from;
        Teams = [.. _teams.Select(one => new TeamPickViewModel(one.Name, Localizer.Plural("TeamMembers", IdsOf(one).Count()), one == team, new RelayCommand(() => Show(one.Id))))];

        if (team is null)
            return;

        _isReading = true;
        Name = team.Name;
        _isReading = false;

        var inside = IdsOf(team).ToHashSet();
        var known = (_accounts?.Characters.Where(character => character.LastPlayed is not null).Select(character => character.Key.ToId()) ?? []).Concat(_bots.Items.Select(bot => bot.Bot.Key.ToId())).Distinct();

        Others = inside.Count > GroupDirectory.MostFollowers ? [] : [.. known.Where(id => !inside.Contains(id)).Select(id => new TeamPickViewModel(NameOf(id), "", false, new RelayCommand(() => Add(id)))).OrderBy(pick => pick.Name, StringComparer.CurrentCultureIgnoreCase)];

        // The one that follows is what the members play: the leader's is any other.
        var profiles = ProfileChoices.Of(Localizer, _profiles.Assets);

        Profiles = [.. profiles.Mine.Where(choice => _profiles.FormOf(_profiles.Assets?.Find<ProfileAsset>(choice.Id!)).Activity?.Id != GroupsModule.ActivityId).Select(choice => new TeamPickViewModel(choice.Name, choice.Detail, choice.Id == team.Profile, new RelayCommand(() => Change(team with { Profile = choice.Id }))))];
        ProfileName = Profiles.FirstOrDefault(pick => pick.IsOn)?.Name ?? Localizer["TeamChooseProfile"];
        Rules = [.. new[] { AbsenceRule.Wait, AbsenceRule.GoOn, AbsenceRule.Stop }.Select(rule => new TeamPickViewModel(Localizer["TeamRule" + rule], Localizer["TeamRuleDetail" + rule], rule == team.Absence, new RelayCommand(() => Change(team with { Absence = rule }))))];
        RuleName = Localizer["TeamRule" + team.Absence];
    }

    private void ReadMembers(TeamChoice team)
    {
        var (activity, settings) = PlayedBy(team);
        var leader = BotOf(team.Leader);
        var followers = team.Followers.Select(BotOf).OfType<BotViewModel>().Where(bot => bot.IsConnected).ToList();
        var notes = new Dictionary<CharacterKey, IReadOnlyList<DepartureNote>>();

        if (leader is { IsConnected: true } && _services is { } services)
        {
            notes = Departure.CheckFollowers(leader.Bot, [.. followers.Select(bot => bot.Bot)], settings, services).ToDictionary();

            // What the profile itself asks of its leader, the way to its zone included, is looked at as the team leaves, as for one alone.
            notes[leader.Bot.Key] = Departure.CheckFollowers(leader.Bot, [leader.Bot], settings, services)[leader.Bot.Key];
        }

        var members = IdsOf(team).Select(id => MemberOf(team, id, leader, notes, activity)).ToList();

        if (!members.SequenceEqual(Members))
            Members = members;

        var away = IdsOf(team).Where(id => BotOf(id) is not { IsConnected: true }).Select(NameOf).ToList();
        var busy = followers.Where(bot => bot.IsActivityRunning && !Follows(bot, team)).ToList();
        var joining = followers.Where(bot => !bot.IsActivityRunning).ToList();
        var leads = leader is { IsConnected: true, IsActivityRunning: true };

        IsPlaying = leads || followers.Exists(bot => Follows(bot, team));
        IsPaused = leader?.IsPaused is true;
        LaunchText = Localizer[leads ? "TeamJoin" : "TeamLaunch"];

        // Never without a member unless the owner chose so, the plan's own words.
        var problem = team.Leader is null || team.Followers.Count is 0 ? Localizer["TeamTooFew"]
            : leader is not { IsConnected: true } ? Localizer.Format("TeamAway", NameOf(team.Leader))
            : leads ? ""
            : Profiles.FirstOrDefault(pick => pick.IsOn) is null ? Localizer["TeamNoProfile"]
            : team.Absence is not AbsenceRule.GoOn && away.Count > 0 ? Localizer.Format(away.Count is 1 ? "TeamAway" : "TeamAwayMany", string.Join(", ", away))
            : team.Absence is not AbsenceRule.GoOn && busy.Count > 0 ? Localizer.Format("TeamBusy", busy[0].Name, busy[0].ActivityName)
            : joining.Count is 0 && !followers.Exists(bot => Follows(bot, team)) ? Localizer["TeamNobody"]
            : "";

        CanLaunch = problem.Length is 0 && (!leads || joining.Count > 0);
        Blocked = problem.Length > 0 ? problem : leads ? Waited(leader!.Bot) : "";
    }

    // Each member the leader waits for, why and since when.
    private string Waited(BotActor leader)
    {
        var now = _time.GetUtcNow();

        return string.Join("\n", leader.WaitingFor.Select(missing =>
            _says!.Say(GroupTexts.Waiting([missing])!) + " · " + Localizer.Format("TeamSince", Lasting(now - leader.WaitedSince.GetValueOrDefault(missing.Key, now)))));
    }

    private string Lasting(TimeSpan time)
    {
        return time < TimeSpan.FromMinutes(1) ? Localizer.Format("ElapsedSeconds", Math.Max(0, (int)time.TotalSeconds))
            : time < TimeSpan.FromHours(1) ? Localizer.Format("ElapsedMinutes", (int)time.TotalMinutes)
            : Localizer.Format("ElapsedHours", (int)time.TotalHours, time.Minutes);
    }

    private string ItemName(int itemId)
    {
        return _tables is not null && _texts is not null && _tables.Items.TryGetItem(itemId, out var item) && _texts.TryGet(Localizer.GameLanguage, item.NameId, out var name) ? name : Localizer.Format("ItemNamed", itemId);
    }

    private bool Follows(BotViewModel bot, TeamChoice team)
    {
        // Started a moment ago, it is in no group yet: its run's name tells it.
        return bot.Bot.Activity is { IsOver: false } run && CharacterKey.TryParseId(team.Leader ?? "", out var leader)
            && (Groups?.MasterOf(bot.Bot.Key) is { } master ? master == leader : run.Title == Localizer.Format("TeamFollows", team.Name));
    }

    private GroupDirectory? Groups => _services?.GetService<Bots>()?.Groups;

    private TeamMemberViewModel MemberOf(TeamChoice team, string id, BotViewModel? leader, Dictionary<CharacterKey, IReadOnlyList<DepartureNote>> notes, BotActivity? activity)
    {
        var isLeader = id == team.Leader;
        var bot = BotOf(id);
        var known = CharacterKey.TryParseId(id, out var key) ? _accounts?.Find(key) : null;
        var level = bot?.Level is { Length: > 0 } seen ? seen : known?.Level is { } kept ? Localizer.Format("Level", kept) : "";
        var role = Localizer[isLeader ? "TeamLeader" : "TeamFollower"] + (level.Length > 0 ? " · " + level : "");

        if (bot is not { IsConnected: true })
            return new TeamMemberViewModel(id, NameOf(id), role, Localizer["TeamStateAway"], Tone.Neutral, "", "", "", isLeader, bot?.Initials ?? "", bot?.PortraitColor ?? BreedColors.Of(known?.BreedId), bot?.Head);

        var problems = (notes.GetValueOrDefault(bot.Bot.Key) ?? []).Where(note => note.IsProblem).Select(note => _says!.Say(note.Text)).ToList();
        var given = (notes.GetValueOrDefault(bot.Bot.Key) ?? []).Where(note => !note.IsProblem).Select(note => _says!.Say(note.Text));
        var missing = leader?.Bot.WaitingFor.Any(one => one.Key == bot.Bot.Key) is true;
        var (state, tone) = bot.IsPaused ? ("TeamStatePaused", Tone.Warning)
            : missing ? ("TeamStateMissing", Tone.Warning)
            : isLeader && bot.IsActivityRunning ? ("TeamStateLeads", Tone.Success)
            : Follows(bot, team) ? ("TeamStateFollows", Tone.Success)
            : bot.IsActivityRunning ? ("TeamStateBusy", Tone.Warning)
            : problems.Count > 0 ? ("TeamStateProblem", Tone.Warning)
            : ("TeamStateReady", Tone.Info);
        var body = string.Join(" · ", new[] { bot.Life is null ? "" : Localizer["Life"] + " " + bot.LifePercentText, bot.LoadPercentText.Length > 0 ? Localizer["Pods"] + " " + bot.LoadPercentText : "", bot.Where }.Where(part => part.Length > 0));
        var supplies = activity is null ? [] : activity.SuppliesOf(bot.Bot.State).Select(supply => ItemName(supply.ItemId) + " × " + supply.Count.ToString("N0", Localizer.Culture));

        return new TeamMemberViewModel(id, bot.Name, role, Localizer[state], tone, body, string.Join(" · ", supplies.Concat(given)), string.Join("\n", problems), isLeader, bot.Initials, bot.PortraitColor, bot.Head);
    }

    // The leader's activity with its settings, made to ask it what it uses up, and never started.
    private (BotActivity? Activity, object? Settings) PlayedBy(TeamChoice team)
    {
        var version = _profiles.Assets?.Version ?? 0;

        if (_played.Profile == team.Profile && _played.Version == version)
            return (_played.Activity, _played.Settings);

        var (definition, json) = team.Profile is { } id ? _profiles.FormOf(_profiles.Assets?.Find<ProfileAsset>(id)) : default;
        var settings = definition is null || json is null ? null : definition.Settings.Read(json).Settings;
        BotActivity? made = null;

        try
        {
            made = definition is null || _services is null ? null : definition.Create(_services, settings);
        }
        catch (Exception exception) when (exception is ActivityException or InvalidOperationException or ArgumentException)
        {
            // Settings that do not hold are said as it starts.
        }

        (_played.Activity as IDisposable)?.Dispose();
        _played = (team.Profile, version, made, settings);

        return (made, settings);
    }

    private void ReadResults()
    {
        var from = (_runs?.Version, _prices?.Version, Localizer.Culture);

        if (from.Equals(_resultsFrom))
            return;

        _resultsFrom = from;
        Results = [.. TeamRunFigures.Of(_runs?.Runs ?? [], _prices).Take(MostResults).Select(RowOf)];
    }

    private TeamResultViewModel RowOf(TeamRunFigures row)
    {
        var time = Localizer.Plural("TeamSessions", row.Sessions) + " · " + Lasting(row.Time);

        if (!row.IsMeasured)
            return new TeamResultViewModel(string.Join(" + ", row.Members), time + " · " + Localizer["TeamLittle"], Localizer.Format("TeamFights", row.Won, row.Lost), "", "", "");

        return new TeamResultViewModel(
            string.Join(" + ", row.Members),
            time,
            Localizer.Format("TeamFightsPerHour", Number(row.PerHour(row.Won)), row.Lost),
            Localizer.Format("TeamReceived", Number(row.PerHour(row.Received))),
            Localizer.Format("TeamLoot", Number(row.PerHour(row.Loot))),
            Localizer.Format("TeamExperience", Number(row.PerHour(row.Experience))));
    }

    private string Number(double figure)
    {
        return Math.Round(figure).ToString("N0", Localizer.Culture);
    }

    private void Show(string id)
    {
        _chosen = id;
        Read();
    }

    private void Read()
    {
        OnPropertyChanged(nameof(HasNone));
        OnPropertyChanged(nameof(HasTeam));
        Refresh(null);
    }

    private void Change(TeamChoice team)
    {
        if (_teams.FindIndex(one => one.Id == team.Id) is var at and >= 0)
            _teams[at] = team;
        else
            _teams.Add(team);

        _chosen = team.Id;
        _preferences?.RememberTeams(_teams);

        // A rule changed while it plays serves at once.
        if (CharacterKey.TryParseId(team.Leader ?? "", out var leader) && Groups is { } groups && groups.FollowersOf(leader).Count > 0)
            groups.Rule(leader, team.Absence);

        Read();
    }

    private void Add(string id)
    {
        if (Team is { } team && !IdsOf(team).Contains(id))
            Change(team.Leader is null ? team with { Leader = id } : team with { Followers = [.. team.Followers, id] });
    }

    partial void OnNameChanged(string value)
    {
        if (!_isReading && Team is { } team && value.Trim() is { Length: > 0 } name && name != team.Name)
            Change(team with { Name = name });
    }

    [RelayCommand]
    private void AddTeam()
    {
        var names = _teams.Select(team => team.Name).ToHashSet(StringComparer.CurrentCultureIgnoreCase);
        var name = Localizer["TeamNewName"];

        for (var number = 2; names.Contains(name); number++)
            name = Localizer.Format("SequenceNewNameNumbered", Localizer["TeamNewName"], number);

        // Who is connected makes the team, as most are made with everyone there: the one chosen leads.
        var online = _bots.Items.Where(bot => bot.IsConnected).OrderByDescending(bot => bot.IsChosen).Select(bot => bot.Bot.Key.ToId()).Take(GroupDirectory.MostFollowers + 1).ToList();

        Change(new TeamChoice(AssetLibrary.NewId(), name, online.FirstOrDefault(), [.. online.Skip(1)]));
    }

    [RelayCommand]
    private void Delete()
    {
        if (Team is not { } team)
            return;

        _teams.Remove(team);
        _chosen = null;
        _preferences?.RememberTeams(_teams);
        Read();
    }

    [RelayCommand]
    private void Lead(string id)
    {
        if (Team is { Leader: { } leader } team && team.Followers.Contains(id))
            Change(team with { Leader = id, Followers = [leader, .. team.Followers.Where(other => other != id)] });
    }

    [RelayCommand]
    private void Remove(string id)
    {
        if (Team is not { } team)
            return;

        Change(id == team.Leader
            ? team with { Leader = team.Followers.Count > 0 ? team.Followers[0] : null, Followers = [.. team.Followers.Skip(1)] }
            : team with { Followers = [.. team.Followers.Where(other => other != id)] });
    }

    // The followers first: the leader's first request already waits for them.
    [RelayCommand(CanExecute = nameof(CanLaunch))]
    private void Launch()
    {
        if (Team is not { Leader: { } leaderId } team || BotOf(leaderId) is not { IsConnected: true } leader || Groups is not { } groups)
            return;

        if (_profiles.Activities.FirstOrDefault(choice => choice.Definition?.Id == GroupsModule.ActivityId)?.Definition is not { } follow || _profiles.BehaviorOf(follow) is not { } behavior)
            return;

        groups.Rule(leader.Bot.Key, team.Absence);

        var failed = new List<string>();

        foreach (var bot in team.Followers.Select(BotOf).OfType<BotViewModel>().Where(bot => bot.IsConnected && !bot.IsActivityRunning).ToList())
        {
            bot.Play(new ProfileAsset { Id = AssetLibrary.NewId(), Name = Localizer.Format("TeamFollows", team.Name), Behavior = behavior.Id, Values = ProfileForms.ValuesOf(behavior, follow.Settings.Write(new FollowSettings { Master = leaderId })) }, follow);

            if (bot.Error is { } error)
                failed.Add(bot.Name + " : " + error);
        }

        // A follower that did not start would be left behind unseen: the leader stays.
        if (failed.Count is 0 && !leader.IsActivityRunning && team.Profile is { } profile)
        {
            leader.Start(profile);

            if (leader.Error is { } error)
                failed.Add(leader.Name + " : " + error);
        }

        _toasts.Show(failed.Count > 0 ? new Toast(string.Join("\n", failed), Tone.Danger) : new Toast(Localizer.Format("TeamStarted", team.Name), Tone.Success));
        Read();
    }

    [RelayCommand]
    private void Pause()
    {
        foreach (var bot in Playing())
            bot.Bot.Pause();
    }

    [RelayCommand]
    private void Resume()
    {
        foreach (var bot in Playing())
            bot.Bot.Resume();
    }

    [RelayCommand]
    private void Stop()
    {
        foreach (var bot in Playing())
            bot.Bot.Activity?.Stop();
    }

    // The leader, and those that follow it: a member playing for itself is not the team's.
    private List<BotViewModel> Playing()
    {
        return Team is not { } team ? [] : [.. IdsOf(team).Select(BotOf).OfType<BotViewModel>().Where(bot => bot.IsConnected && bot.IsActivityRunning && (bot.Bot.Key.ToId() == team.Leader || Follows(bot, team)))];
    }
}
