using System.Collections.Immutable;
using System.Collections.ObjectModel;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.App.Controls;
using D3B.App.Localization;
using D3B.App.ViewModels.Quests;
using D3B.App.ViewModels.Sequences;
using D3B.App.ViewModels.Statistics;
using D3B.App.ViewModels.Studio;
using D3B.Bot.Activities;
using D3B.Bot.Characters;
using D3B.Storage.Events;
using D3B.Storage.Runs;
using D3B.Studio.Assets;
using D3B.Studio.Behaviors;
using D3B.Studio.Routes;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.App.ViewModels.Planning;

/// <summary>The plannings: the lists of steps that play profiles, shown on the day's line, who stops and when, and what the day came to (D792 to D797).</summary>
/// <remarks>A planning is a list of steps as any other, which the steps' editor edits: the page only shows it in time and plays it.</remarks>
internal sealed partial class PlanningViewModel : ObservableObject
{
    private const int MostRuns = 10;
    private const int MostNamed = 4;

    private static readonly TimeSpan _shortest = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan _recent = TimeSpan.FromDays(2);

    private readonly BotsViewModel _bots;
    private readonly SequencesViewModel _sequences;
    private readonly StatisticsViewModel _statistics;
    private CharacterVariables? _variables;
    private RunBook? _runs;
    private EventBook? _events;
    private TimeProvider _time = TimeProvider.System;
    private CharacterKey? _chosen;
    private string? _list;
    private object? _shown;

    /// <summary>Gets the app's texts.</summary>
    public Localizer Localizer { get; }

    /// <summary>Gets the stop planned.</summary>
    public ScheduledStopViewModel Stop { get; }

    /// <summary>Gets the connected characters.</summary>
    public ObservableCollection<QuestCharacterViewModel> Characters { get; } = [];

    /// <summary>Gets the character that plays.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCharacter))]
    public partial BotViewModel? Character { get; private set; }

    /// <summary>Gets what shows.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPlan), nameof(IsStop), nameof(IsDay))]
    public partial PlanningTab Tab { get; private set; }

    /// <summary>Gets the plannings, by name.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNone))]
    public partial IReadOnlyList<PlanningRowViewModel> Plannings { get; private set; } = [];

    /// <summary>Gets the planning shown.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPlanning))]
    public partial PlanningRowViewModel? Planning { get; private set; }

    /// <summary>Gets its steps on the day's line.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<PlanStepViewModel> Steps { get; private set; } = [];

    /// <summary>Gets when it should end, and at the latest.</summary>
    [ObservableProperty]
    public partial string EndText { get; private set; } = "";

    /// <summary>Gets what keeps it from starting, or what the last start met.</summary>
    [ObservableProperty]
    public partial string Problem { get; private set; } = "";

    /// <summary>Gets whether the character plays it.</summary>
    [ObservableProperty]
    public partial bool IsPlaying { get; private set; }

    /// <summary>Gets whether it can start.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PlayCommand))]
    public partial bool CanPlay { get; private set; }

    /// <summary>Gets the step it was cut at, as its button says; empty when it was not.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanResume))]
    public partial string ResumeText { get; private set; } = "";

    /// <summary>Gets whether yesterday's report shows, rather than today's.</summary>
    [ObservableProperty]
    public partial bool IsYesterday { get; private set; }

    /// <summary>Gets what the day brought and cost.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<StatisticsTileViewModel> Figures { get; private set; } = [];

    /// <summary>Gets what was finished.</summary>
    [ObservableProperty]
    public partial string Finished { get; private set; } = "";

    /// <summary>Gets what is stuck.</summary>
    [ObservableProperty]
    public partial string Stuck { get; private set; } = "";

    /// <summary>Gets what is left for the next day.</summary>
    [ObservableProperty]
    public partial string Left { get; private set; } = "";

    /// <summary>Gets whether a character is connected.</summary>
    public bool HasCharacter => Character is not null;

    /// <summary>Gets whether the project has no planning.</summary>
    public bool HasNone => Plannings.Count is 0;

    /// <summary>Gets whether a planning shows.</summary>
    public bool HasPlanning => Planning is not null;

    /// <summary>Gets whether it can be taken up where it was cut.</summary>
    public bool CanResume => ResumeText.Length > 0;

    /// <summary>Gets whether the plannings show.</summary>
    public bool IsPlan => Tab is PlanningTab.Plan;

    /// <summary>Gets whether the stop shows.</summary>
    public bool IsStop => Tab is PlanningTab.Stop;

    /// <summary>Gets whether the day's report shows.</summary>
    public bool IsDay => Tab is PlanningTab.Day;

    /// <summary>Initializes a new instance of the <see cref="PlanningViewModel"/> class.</summary>
    /// <param name="localizer">The app's texts.</param>
    /// <param name="bots">The characters.</param>
    /// <param name="sequences">The lists of steps and their editor.</param>
    /// <param name="statistics">What reckons a day.</param>
    /// <param name="stop">The stop planned.</param>
    public PlanningViewModel(Localizer localizer, BotsViewModel bots, SequencesViewModel sequences, StatisticsViewModel statistics, ScheduledStopViewModel stop)
    {
        Localizer = localizer;
        _bots = bots;
        _sequences = sequences;
        _statistics = statistics;
        Stop = stop;
    }

    /// <summary>Reads the plannings, the character's place in the one shown, and the day.</summary>
    /// <param name="services">The host's services, once it runs.</param>
    public void Refresh(IServiceProvider? services)
    {
        if (services is not null && _variables is null)
        {
            _variables = services.GetService<CharacterVariables>();
            _runs = services.GetService<RunBook>();
            _events = services.GetService<EventBook>();
            _time = services.GetService<TimeProvider>() ?? TimeProvider.System;
        }

        ReadCharacters();

        var now = _time.GetLocalNow();

        // The line moves with the minute, and with what it is made of.
        var shown = (Tab, IsYesterday, _list, (Character?.Bot.Key, Character?.IsActivityRunning, Character?.Error), _sequences.Library?.Version, (_runs?.Version, _events?.Version), (now.Date, now.Hour, now.Minute), Localizer.Culture, Place() is { } place ? string.Join('|', place.Steps) + place.IsOver : "");

        if (shown.Equals(_shown))
            return;

        _shown = shown;

        if (Tab is PlanningTab.Day)
            ReadDay(now);
        else if (Tab is PlanningTab.Plan)
            ReadPlan(now);
    }

    private void Read()
    {
        _shown = null;
        Refresh(null);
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

    private PlanProgress? Place()
    {
        return _variables is { } variables && Character?.Bot.Key is { } key && _list is { } list ? PlanProgress.Of(variables, key, list) : null;
    }

    private void ReadPlan(DateTimeOffset now)
    {
        var lists = (_sequences.Library?.OfType<BehaviorAsset>() ?? [])
            .Where(behavior => !behavior.IsGiven && BehaviorSequences.PlaysProfiles(behavior) && BehaviorSequences.Read(behavior) is not null)
            .OrderBy(behavior => behavior.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        var list = lists.Find(behavior => behavior.Id == _list) ?? (lists.Count > 0 ? lists[0] : null);

        _list = list?.Id;
        Plannings = [.. lists.Select(behavior => new PlanningRowViewModel(behavior.Id, behavior.Name, Localizer.Plural("SequenceStepsDetail", BehaviorSequences.Read(behavior)!.Steps.Length), behavior == list, new RelayCommand(() => ShowList(behavior.Id))))];
        Planning = Plannings.FirstOrDefault(row => row.IsSelected);

        if (list is null || _sequences.Library is not { } library)
        {
            (Steps, EndText, Problem, ResumeText, IsPlaying, CanPlay) = ([], "", "", "", false, false);

            return;
        }

        var steps = BehaviorSequences.Read(list)!.Steps;
        var place = Place();

        IsPlaying = Character is { IsActivityRunning: true } playing && NamesOf(library, list).Contains(playing.ActivityName);

        var spans = PlanSpan.Of([.. steps.Select(LengthOf)], place, IsPlaying, now);
        var free = Character is { IsActivityRunning: false };
        var (first, last) = (spans.Min(span => span.From), spans.Max(span => span.To));
        var line = Math.Max(1, (last - first).TotalSeconds);
        var unset = steps.ToList().FindIndex(step => step.Node == BehaviorSequences.PlayProfile && (ChosenOf(step) is not { } chosen || library.Find<ProfileAsset>(chosen.Profile) is null));

        Steps = [.. steps.Select((step, index) => RowOf(step, index, spans[index]))];
        CanPlay = free && unset < 0;
        Problem = unset >= 0 ? Localizer.Format("PlanningNoProfile", unset + 1) : Character?.Error ?? "";
        ResumeText = !IsPlaying && free && unset < 0 && place is { Next: { } next } && next > 0 && place.Steps.Length == steps.Length ? Localizer.Format("PlanningResume", next + 1) : "";
        EndText = spans.All(span => span.End is not StepEnd.None)
            ? Localizer.Format("PlanningEnded", Hour(last))
            : Localizer.Format("PlanningEnds", Hour(last), Hour(spans.Max(span => span.Latest)));

        PlanStepViewModel RowOf(NodeCall step, int index, PlanSpan span)
        {
            return new PlanStepViewModel
            {
                Number = (index + 1).ToString(Localizer.Culture),
                Name = NameOf(step),
                Detail = DetailOf(step),
                Hours = span.End is StepEnd.Before || (span.End is StepEnd.GivenUp && span.From == span.To) ? "" : Hour(span.From) + " – " + Hour(span.To),
                Length = span.To - span.From < _shortest ? "" : (span.End is StepEnd.None && !span.IsPlaying ? "≈ " : "") + Span(span.To - span.From),
                State = Localizer[span.IsPlaying ? "PlanStepPlaying" : "PlanStep" + span.End],
                Tone = span.IsPlaying ? Tone.Info : span.End switch { StepEnd.Done => Tone.Success, StepEnd.GivenUp => Tone.Danger, StepEnd.TimeUp => Tone.Warning, _ => Tone.Neutral },
                From = 100 * (span.From - first).TotalSeconds / line,
                To = 100 * (span.To - first).TotalSeconds / line,
                BeginCommand = new RelayCommand(() => Start(index)),
                CanBegin = index > 0 && free && unset < 0,
            };
        }
    }

    // As many minutes as the profile's last sessions took, never more than the step lets it: the whole of them for one never played.
    private PlanStep LengthOf(NodeCall step)
    {
        if (ChosenOf(step) is not { } chosen)
            return step.Node == RouteActions.Wait && step.Values.GetValueOrDefault("Seconds") is JsonValue wait && wait.TryGetValue<int>(out var seconds) ? new PlanStep(TimeSpan.FromSeconds(seconds), TimeSpan.FromSeconds(seconds)) : default;

        var most = TimeSpan.FromMinutes(chosen.Minutes);
        var name = _sequences.Library?.Find<ProfileAsset>(chosen.Profile)?.Name;
        var past = (_runs?.Runs ?? []).Where(run => run.Title == name && run.Outcome is ActivityOutcome.Done && run.StoppedAt - run.StartedAt >= _shortest).Take(MostRuns).ToList();

        if (past.Count is 0 || step.Repeat.Kind is RepeatKind.Until or RepeatKind.Forever)
            return new PlanStep(most, most);

        var expected = past.Average(run => (run.StoppedAt - run.StartedAt).TotalMinutes) * (step.Repeat.Kind is RepeatKind.Times ? step.Repeat.Count : 1);

        return new PlanStep(TimeSpan.FromMinutes(Math.Min(expected, chosen.Minutes)), most);
    }

    private object? SettingsOf(NodeCall step)
    {
        return _sequences.Nodes?.TryGet(step.Node, out var definition) is true ? RouteActionCalls.Read(definition, step).Settings : null;
    }

    private ProfileStepValues? ChosenOf(NodeCall step)
    {
        return step.Node == BehaviorSequences.PlayProfile ? SettingsOf(step) as ProfileStepValues : null;
    }

    private string NameOf(NodeCall step)
    {
        return ChosenOf(step) is { } chosen
            ? _sequences.Library?.Find<ProfileAsset>(chosen.Profile)?.Name ?? Localizer["ProfileStepChoose"]
            : Localizer[SequenceEditorViewModel.NameKeyOf(step.Node)];
    }

    private string DetailOf(NodeCall step)
    {
        var said = new List<string>();

        if (ChosenOf(step) is { } chosen)
            said.Add(Localizer.Format("PlanStepMost", Span(TimeSpan.FromMinutes(chosen.Minutes))));

        if (step.Repeat.Kind is RepeatKind.Times)
            said.Add(Localizer.Format("PlanStepTimes", step.Repeat.Count));
        else if (step.Repeat is { Kind: RepeatKind.Until, Condition: { } until } && _sequences.Nodes?.TryGet(until.Node, out var condition) is true)
            said.Add(Localizer.Format("PlanStepUntil", SaidOf(condition, until)));

        if (ChosenOf(step) is { } failing)
            said.Add(Localizer["PlanStep" + failing.OnFailure]);

        return string.Join(" · ", said);
    }

    private string SaidOf(NodeDefinition condition, NodeCall call)
    {
        var settings = RouteActionCalls.Read(condition, call).Settings;

        return SlotPattern().Replace(condition.Sentence.In(Localizer.Culture), slot => condition.Values.All.FirstOrDefault(setting => setting.Key == slot.Groups[1].Value)?.GetValue(settings!) is int number ? number.ToString("N0", Localizer.Culture) : "…");
    }

    [GeneratedRegex(@"\{(\w+)\}", RegexOptions.CultureInvariant)]
    private static partial Regex SlotPattern();

    private static HashSet<string> NamesOf(AssetLibrary library, BehaviorAsset list)
    {
        return [list.Name, .. library.OfType<ProfileAsset>().Where(profile => profile.Behavior == list.Id).Select(profile => profile.Name)];
    }

    private string Hour(DateTimeOffset at)
    {
        return TimeZoneInfo.ConvertTime(at, _time.LocalTimeZone).ToString("t", Localizer.Culture);
    }

    private string Span(TimeSpan time)
    {
        return time < TimeSpan.FromHours(1) ? Localizer.Format("ElapsedMinutes", (int)Math.Round(time.TotalMinutes)) : Localizer.Format("ElapsedHours", (int)time.TotalHours, time.Minutes);
    }

    // The profile of the project that plays the list, for its name in the statistics, else the list itself.
    private void Start(int? step)
    {
        if (!CanPlay || Character is not { } character || _sequences.Library is not { } library || _variables is not { } variables || library.Find<BehaviorAsset>(_list!) is not { } list)
            return;

        var steps = BehaviorSequences.Read(list)!.Steps.Length;
        var place = PlanProgress.Of(variables, character.Bot.Key, list.Id);

        // What was asked and never started is forgotten: a start begins at the first step unless it is asked otherwise now.
        if (step is { } at)
            (place?.Steps.Length == steps ? place with { ResumeAt = at, IsOver = false } : new PlanProgress(_time.GetUtcNow(), [], false, at)).Keep(variables, character.Bot.Key, list.Id);
        else if (place?.ResumeAt is not null)
            (place with { ResumeAt = null }).Keep(variables, character.Bot.Key, list.Id);

        character.Play(library.OfType<ProfileAsset>().FirstOrDefault(profile => profile.Behavior == list.Id) ?? new ProfileAsset { Id = AssetLibrary.NewId(), Name = list.Name, Behavior = list.Id }, null);
        Read();
    }

    private void ReadDay(DateTimeOffset now)
    {
        var day = DateOnly.FromDateTime(now.Date).AddDays(IsYesterday ? -1 : 0);
        var runs = (_runs?.Runs ?? []).Where(run => run.EndedAt is not null && DayOf(run.StoppedAt) == day).ToList();
        var stuck = (_events?.Events ?? []).Where(one => one.IsOpen && DayOf(one.LastAt) == day).ToList();

        Figures = _statistics.TilesOf(day);
        Finished = Listed(runs.Where(run => run.Outcome is ActivityOutcome.Done).GroupBy(TitleOf).Select(group => group.Count() > 1 ? Localizer.Format("PlanningTimes", group.Key, group.Count()) : group.Key), "PlanningNothingFinished");
        Stuck = Listed(stuck.Select(one => Localizer.Format("PlanningStuckOne", one.Name, one.Activity, Localizer["Event" + one.Kind])), "PlanningNothingStuck");

        // The runs come from the last: a title's first is how it stands.
        var failed = runs.DistinctBy(run => (run.AccountId, run.CharacterId, TitleOf(run))).Where(run => run.Outcome is ActivityOutcome.Failed).Select(run => Localizer.Format("PlanningAgain", TitleOf(run), run.CharacterName));
        var cut = _variables is { } variables && _sequences.Library is { } library
            ? PlanProgress.All(variables)
                .Where(kept => kept.Place.Next is > 0 && now - kept.Place.Started < _recent && _bots.Items.FirstOrDefault(bot => bot.Bot.Key == kept.Character) is not { IsActivityRunning: true })
                .Select(kept => (Name: library.Find<BehaviorAsset>(kept.List)?.Name, Step: kept.Place.Next!.Value + 1))
                .Where(kept => kept.Name is not null).Select(kept => Localizer.Format("PlanningTakeUp", kept.Name!, kept.Step))
            : [];

        Left = Listed(cut.Concat(failed), "PlanningNothingLeft");
    }

    private static string TitleOf(RunRecord run)
    {
        return run.Title is { Length: > 0 } named ? named : run.Activity;
    }

    private DateOnly DayOf(DateTimeOffset at)
    {
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(at, _time.LocalTimeZone).Date);
    }

    private string Listed(IEnumerable<string> names, string none)
    {
        var all = names.Distinct(StringComparer.Ordinal).ToList();
        var said = string.Join("\n", all.Take(MostNamed));

        return all.Count is 0 ? Localizer[none] : all.Count > MostNamed ? said + "\n" + Localizer.Format("PlanningMore", all.Count - MostNamed) : said;
    }

    private void ShowCharacter(BotViewModel bot)
    {
        _chosen = bot.Bot.Key;
        Character = null;
        Read();
    }

    private void ShowList(string id)
    {
        _list = id;
        Read();
    }

    [RelayCommand]
    private void ShowTab(PlanningTab tab)
    {
        Tab = tab;
        Read();
    }

    [RelayCommand]
    private void ShowDay(bool yesterday)
    {
        IsYesterday = yesterday;
        Read();
    }

    [RelayCommand(CanExecute = nameof(CanPlay))]
    private void Play()
    {
        Start(null);
    }

    [RelayCommand]
    private void Resume()
    {
        if (Place()?.Next is { } next)
            Start(next);
    }

    [RelayCommand]
    private void StopPlaying()
    {
        Character?.Bot.Activity?.Stop();
    }

    [RelayCommand]
    private void Edit()
    {
        if (_list is { } list)
            _sequences.OpenList(list);
    }

    // A new planning is a list whose one step plays a profile still to be chosen: its editor opens on it.
    [RelayCommand]
    private async Task AddAsync()
    {
        if (_sequences.Library is not { } library)
            return;

        var names = library.OfType<BehaviorAsset>().Select(behavior => behavior.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var name = Localizer["PlanningNewName"];

        for (var number = 2; names.Contains(name); number++)
            name = Localizer.Format("SequenceNewNameNumbered", Localizer["PlanningNewName"], number);

        if (await _sequences.MakeAsync("", name).ConfigureAwait(true) is not { } made)
            return;

        await library.SaveAsync(BehaviorSequences.Write(made, new BehaviorSequence([new NodeCall(BehaviorSequences.PlayProfile, ImmutableSortedDictionary<string, JsonNode?>.Empty)], StepRepeat.Once)), CancellationToken.None).ConfigureAwait(true);
        _list = made.Id;
        Read();
        Edit();
    }
}
