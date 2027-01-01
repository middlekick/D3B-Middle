using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.App.Hosting;
using D3B.App.Localization;
using D3B.App.ViewModels.Prices;
using D3B.App.ViewModels.Smithmagic;
using D3B.App.ViewModels.Statistics;
using D3B.Bot.Activities;
using D3B.Bot.Banks;
using D3B.Bot.Characters;
using D3B.Bot.Ledgers;
using D3B.Bot.Prices;
using D3B.Data;
using D3B.Data.Texts;
using D3B.Data.World;
using D3B.Storage.Runs;
using D3B.Studio.Assets;
using D3B.Studio.Targets;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.App.ViewModels.Targets;

/// <summary>Several results asked for together (D829, D830): what is had, what the rest costs, one start for all of it, and two equipments side by side.</summary>
internal sealed partial class SetsViewModel : ObservableObject
{
    // The average of the day is not the price of the lot: a fifth more is kept for each step, within what is left.
    private const int Margin = 5;

    private const string Worn = "worn";

    private readonly AppPreferences? _preferences;
    private readonly TargetsViewModel _targets;
    private readonly List<(Target Target, int Left)> _next = [];

    private GameTables? _tables;
    private ItemOrigins? _origins;
    private SmithmagicNames? _names;
    private GameIcons? _icons;
    private PriceBook? _prices;
    private BankLedger? _banks;
    private SpendingGate? _gate;
    private RunBook? _runs;
    private GameTextFormatter? _says;
    private ActivityCatalog? _activities;
    private SetReader? _reader;
    private CultureInfo? _culture;
    private BotViewModel? _character;
    private object? _shown;
    private string? _chosen;
    private string? _edited;
    private bool _filling;

    /// <summary>Gets the texts.</summary>
    public Localizer Localizer { get; }

    /// <summary>Gets or sets what shows an item's own sheet of the goals' page, when it has one; it says whether it did.</summary>
    public Func<int, bool>? SheetRequested { get; set; }

    /// <summary>Gets or sets what shows the results' page.</summary>
    public Action? TargetsRequested { get; set; }

    /// <summary>Gets the sets of the character shown.</summary>
    public ObservableCollection<SetRowViewModel> Rows { get; } = [];

    /// <summary>Gets the set shown.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSheet), nameof(IsEmpty))]
    public partial SetRowViewModel? Selected { get; private set; }

    /// <summary>Gets whether the form is open.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSheet), nameof(IsEmpty))]
    public partial bool IsMaking { get; private set; }

    /// <summary>Gets its results, in their order.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<SetStepViewModel> Steps { get; private set; } = [];

    /// <summary>Gets what is left to have, and what it costs.</summary>
    [ObservableProperty]
    public partial string Left { get; private set; } = "";

    /// <summary>Gets what keeps it from starting, or what stopped it the last time.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasBlock))]
    public partial string Block { get; private set; } = "";

    /// <summary>Gets whether something is to be told.</summary>
    public bool HasBlock => Block.Length > 0;

    /// <summary>Gets or sets the most a start may pay for all of it.</summary>
    [ObservableProperty]
    public partial decimal? Budget { get; set; } = 0;

    /// <summary>Gets what the ways may be chosen for.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<StatisticsOptionViewModel> Aims { get; private set; } = [];

    /// <summary>Gets or sets what the ways are chosen for.</summary>
    [ObservableProperty]
    public partial StatisticsOptionViewModel? Aim { get; set; }

    /// <summary>Gets whether something of it may be played.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StartCommand))]
    public partial bool CanStart { get; private set; }

    /// <summary>Gets whether it is being played.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StopCommand))]
    public partial bool IsRunning { get; private set; }

    /// <summary>Gets the equipments it may be compared with.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<StatisticsOptionViewModel> Others { get; private set; } = [];

    /// <summary>Gets or sets the one it is compared with.</summary>
    [ObservableProperty]
    public partial StatisticsOptionViewModel? Other { get; set; }

    /// <summary>Gets the characteristics of both.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLines))]
    public partial IReadOnlyList<SetLineViewModel> Lines { get; private set; } = [];

    /// <summary>Gets whether there is something to compare.</summary>
    public bool HasLines => Lines.Count > 0;

    /// <summary>Gets or sets the name given in the form.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateCommand))]
    public partial string NewName { get; set; } = "";

    /// <summary>Gets or sets the results given in the form, one a line.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateCommand))]
    public partial string NewText { get; set; } = "";

    /// <summary>Gets what was understood of them.</summary>
    [ObservableProperty]
    public partial string Understood { get; private set; } = "";

    /// <summary>Gets the lines nothing matches.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<string> Unknown { get; private set; } = [];

    /// <summary>Gets whether the set shown shows.</summary>
    public bool IsSheet => Selected is not null && !IsMaking;

    /// <summary>Gets whether none was made yet.</summary>
    public bool IsEmpty => Selected is null && !IsMaking;

    private CharacterState? State => _character?.Bot.State;

    private CultureInfo Culture => Localizer.Culture;

    /// <summary>Initializes a new instance of the <see cref="SetsViewModel"/> class.</summary>
    /// <param name="localizer">The texts.</param>
    /// <param name="preferences">What keeps the sets, or <see langword="null"/>.</param>
    /// <param name="targets">The results asked for one by one, whose ways these take.</param>
    public SetsViewModel(Localizer localizer, AppPreferences? preferences, TargetsViewModel targets)
    {
        Localizer = localizer;
        _preferences = preferences;
        _targets = targets;
    }

    /// <summary>Reads the game again, and the sets as something they are drawn from moves.</summary>
    /// <param name="services">The host's services; <see langword="null"/> while it does not run.</param>
    /// <param name="character">The character shown, if one is connected.</param>
    public void Refresh(IServiceProvider? services, BotViewModel? character)
    {
        if (services is not null && _tables is null && services.GetService<GameTables>() is { } tables)
        {
            var texts = services.GetService<GameTexts>();
            var world = services.GetService<GameWorld>();

            _tables = tables;
            _origins = new ItemOrigins(Localizer, tables, texts, world, services.GetService<FarmEstimator>());
            _names = new SmithmagicNames(Localizer, tables, texts);
            _icons = GameIcons.Of(tables);
            _prices = services.GetService<PriceBook>();
            _banks = services.GetService<BankLedger>();
            _gate = services.GetService<SpendingGate>();
            _runs = services.GetService<RunBook>();
            _says = new GameTextFormatter(Localizer, world, texts, tables);
            _activities = services.GetService<ActivityCatalog>();
        }

        _character = character;

        if (_tables is null)
            return;

        var state = State;
        var shown = ((character, character?.IsActivityRunning, character?.Error, Culture), (state?.Inventory, state?.Jobs, state?.Level, state?.Kamas, Bank()), (_runs?.Version, _prices?.For(state?.ServerId ?? 0)), (_chosen, _preferences?.Sets, Other?.Key, _gate?.Today, _gate?.PerDay, _gate?.PerSession));

        if (shown.Equals(_shown))
            return;

        _shown = shown;
        Read();
    }

    private KnownBank? Bank()
    {
        return State is { } state && _banks is not null && _banks.TryGet(state.Key.AccountId, state.ServerId, out var bank) ? bank : null;
    }

    private string Number(long number)
    {
        return number.ToString("N0", Culture);
    }

    private long WornOf(Target step)
    {
        return step.IsItem ? State?.Inventory.Values.Count(stack => stack.ItemId == step.ThingId && stack.IsWorn) ?? 0 : 0;
    }

    private void Read()
    {
        if (!Culture.Equals(_culture))
        {
            var (aim, other) = (Aim?.Key ?? nameof(TargetStrategies.Cheapest), Other?.Key);

            _culture = Culture;
            _reader = null;
            _filling = true;
            Aims = [.. new[] { TargetStrategies.Cheapest, TargetStrategies.Balanced, TargetStrategies.Fastest }.Select(each => new StatisticsOptionViewModel($"{each}", Localizer[$"SetAim{each}"]))];
            Aim = Aims.First(each => each.Key == aim);
            Others = [];
            Other = new StatisticsOptionViewModel(other ?? Worn, "");
            _filling = false;
        }

        var id = _character?.Bot.Key.ToId();
        var mine = (_preferences?.Sets ?? []).Where(choice => id is null || choice.Character == id).ToList();

        if (!mine.SequenceEqual(Rows.Select(row => row.Choice)))
        {
            Rows.Clear();

            foreach (var choice in mine)
                Rows.Add(new SetRowViewModel(choice, Show));
        }

        Selected = Rows.FirstOrDefault(row => row.Choice.Id == _chosen) ?? Rows.FirstOrDefault();

        foreach (var row in Rows)
        {
            var had = row.Choice.Steps.Count(step => Had(step) >= step.Amount);

            row.IsSelected = row == Selected && !IsMaking;
            row.IsReached = State is not null && had == row.Choice.Steps.Count;
            row.Share = State is null ? 0 : 100.0 * had / row.Choice.Steps.Count;
            row.Standing = State is null ? row.Choice.Player : row.IsReached ? Localizer["TargetReached"] : $"{had} / {row.Choice.Steps.Count}";
        }

        ReadSheet();
        ReadOthers();
        ReadLines();
    }

    // What is worn counts: an equipment is asked for to be worn.
    private long Had(Target step)
    {
        return TargetProgress.Of(step, State, Bank()) + WornOf(step);
    }

    private void ReadSheet()
    {
        _next.Clear();

        if (Selected is not { } row)
        {
            (Steps, Left, Block, CanStart, IsRunning) = ([], "", "", false, false);

            return;
        }

        var choice = row.Choice;
        var aim = Enum.Parse<TargetStrategies>(Aim!.Key!);
        var steps = new List<SetStepViewModel>();
        var (lacking, cost, unpriced, asksMore) = (0, 0L, false, false);
        var purse = State is { } state ? Math.Min(choice.Budget, _gate?.LeftFor(state.Key, 0) ?? choice.Budget) : 0;

        _filling = true;
        Budget = choice.Budget;
        _filling = false;

        foreach (var step in choice.Steps)
        {
            var had = Had(step);
            var standing = State is null ? "" : $"{Number(had)} / {Number(step.Amount)}";
            var open = new RelayCommand(() => OpenStep(step));
            var icon = step.IsItem ? _icons?.Item(step.ThingId) : null;

            if (State is null || had >= step.Amount)
            {
                steps.Add(new SetStepViewModel(_targets.Describe(step), icon, State is null ? SetStepState.ByHand : SetStepState.Done, standing, "", open));

                continue;
            }

            // ponytail: a craft may use up what another line asks for; that line is then lacking again. Reserve it if sets mix both often.
            // The worn ones are had already: the ways are asked for the others alone.
            var asked = step with { Amount = step.Amount - (int)WornOf(step) };
            var offers = _targets.OffersFor(asked);

            lacking++;

            if (offers.Count is 0)
            {
                steps.Add(new SetStepViewModel(_targets.Describe(step), icon, SetStepState.ByHand, standing, Localizer["SetByHand"] + (step.IsItem && _origins!.Of(step.ThingId).Text is { Length: > 0 } origin ? " " + origin : ""), open));

                continue;
            }

            var offer = offers.FirstOrDefault(each => each.Strategies.HasFlag(aim)) ?? offers.FirstOrDefault(each => aim is TargetStrategies.Balanced && each.Strategies.HasFlag(TargetStrategies.Fastest)) ?? offers[0];
            var isDear = offer.Buys && (offer.IsCostPartial || offer.Cost > purse);

            if (!isDear)
            {
                var kept = offer.Buys ? Math.Min(purse, offer.Cost + (offer.Cost / Margin)) : 0;

                purse -= kept;
                _next.Add((TargetsViewModel.Set(asked, offer) with { Budget = (int)kept }, (int)(step.Amount - had)));
            }

            cost += offer.Buys ? offer.Cost : 0;
            unpriced |= offer.IsCostPartial;
            asksMore |= isDear;
            steps.Add(new SetStepViewModel(_targets.Describe(step), icon, isDear ? SetStepState.TooDear : SetStepState.Ready, standing, $"{_targets.NameOf(offer, asked)} · {_targets.CostOf(offer, asked)}", open));
        }

        Steps = steps;
        Left = State is null ? "" : lacking is 0 ? Localizer["SetNothingLeft"] : Localizer.Plural("SetLeft", lacking) + " · " + Localizer.Format("TargetCost", Number(cost)) + (unpriced ? " · " + Localizer["TargetCostPartial"] : "");
        IsRunning = _character is { IsActivityRunning: true } && _character.Bot.Activity?.Title == row.Name;
        Block = IsRunning || State is null || lacking is 0 ? "" : BlockOf(row, asksMore);
        CanStart = _next.Count > 0 && _character is { IsActivityRunning: false };
    }

    private string BlockOf(SetRowViewModel row, bool asksMore)
    {
        if (_character?.Error is { Length: > 0 } error)
            return error;

        // The last played comes first.
        var last = (_runs?.Runs ?? []).FirstOrDefault(run => run.Title == row.Name && run.CharacterId == State?.Key.CharacterId && run.EndedAt is not null);
        var said = last is null ? "" : Localizer.Format("TargetLast", last.StoppedAt.ToLocalTime().ToString("g", Culture), last.Reasons.Count > 0 ? string.Join(" ", last.Reasons.Select(reason => _says!.Say(reason.Text))) : Localizer["TargetLastShort"]);

        return string.Join(" ", new[] { asksMore ? Localizer["SetTooDear"] : "", said }.Where(text => text.Length > 0));
    }

    private void ReadOthers()
    {
        List<StatisticsOptionViewModel> others = [new(Worn, Localizer["SetWorn"]), .. Rows.Where(row => row != Selected).Select(row => new StatisticsOptionViewModel(row.Choice.Id, row.Name))];

        if (others.SequenceEqual(Others))
            return;

        var chosen = Other?.Key;

        _filling = true;
        Others = others;
        Other = others.Find(other => other.Key == chosen) ?? others[0];
        _filling = false;
    }

    private void ReadLines()
    {
        if (Selected is not { } row || Gives(row.Choice) is not { Count: > 0 } mine)
        {
            Lines = [];

            return;
        }

        var other = Other?.Key is Worn or null ? GivesWorn() : Rows.FirstOrDefault(each => each.Choice.Id == Other.Key) is { } compared ? Gives(compared.Choice) : [];

        Lines =
        [
            .. mine.Keys.Union(other.Keys).Select(key => (Name: (mine.TryGetValue(key, out var known) ? known : other[key]).Name, Mine: mine.GetValueOrDefault(key).Value, Other: other.GetValueOrDefault(key).Value))
                .OrderByDescending(line => Math.Abs(line.Mine - line.Other)).ThenBy(line => line.Name, StringComparer.Create(Culture, true))
                .Select(line => new SetLineViewModel(line.Name, Number(line.Mine), Number(line.Other), (line.Mine - line.Other).ToString("+#,0;-#,0;0", Culture), line.Mine > line.Other, line.Mine < line.Other)),
        ];
    }

    // An equipment to come is reckoned at the middle of its range; one worn, at what it was rolled.
    private Dictionary<int, (string Name, long Value)> Gives(SetChoice choice)
    {
        return Summed(choice.Steps.Where(step => step.IsItem).SelectMany(step => _tables!.ItemLines.LinesOf(step.ThingId).ToArray().Select(line => (line.EffectId, Value: (line.Max > line.Min ? (line.Min + line.Max) / 2.0 : line.Min) * step.Amount))));
    }

    private Dictionary<int, (string Name, long Value)> GivesWorn()
    {
        return Summed((State?.Inventory.Values ?? []).Where(stack => stack.IsWorn).SelectMany(stack => stack.Effects.Select(effect => (effect.Key, (double)effect.Value))));
    }

    private Dictionary<int, (string Name, long Value)> Summed(IEnumerable<(int EffectId, double Value)> effects)
    {
        return effects.Select(each => (Effect: _tables!.Effects.TryGetEffect(each.EffectId, out var effect) ? effect : default, each.Value)).Where(each => each.Effect.Characteristic > 0)
            .GroupBy(each => each.Effect.Characteristic)
            .ToDictionary(same => same.Key, same => (_names!.Effect(same.OrderBy(each => each.Effect.Operator is '-').First().Effect.Id), (long)Math.Round(same.Sum(each => each.Effect.Operator is '-' ? -each.Value : each.Value))));
    }

    private void Show(SetRowViewModel row)
    {
        IsMaking = false;
        _chosen = row.Choice.Id;
        _shown = null;
        Refresh(null, _character);
    }

    private void OpenStep(Target step)
    {
        if (step.IsItem && SheetRequested?.Invoke(step.ThingId) is true)
            return;

        _targets.Open(step);
        TargetsRequested?.Invoke();
    }

    partial void OnBudgetChanged(decimal? value)
    {
        if (!_filling && Selected is { } row)
            Keep(row.Choice with { Budget = (int)Math.Clamp(value ?? 0, 0, int.MaxValue) });
    }

    partial void OnAimChanged(StatisticsOptionViewModel? value)
    {
        Again();
    }

    partial void OnOtherChanged(StatisticsOptionViewModel? value)
    {
        Again();
    }

    private void Again()
    {
        if (_filling)
            return;

        _shown = null;
        Refresh(null, _character);
    }

    private void Keep(SetChoice choice)
    {
        _preferences?.RememberSets(_preferences.Sets.Any(other => other.Id == choice.Id) ? _preferences.Sets.Select(other => other.Id == choice.Id ? choice : other) : [.. _preferences.Sets, choice]);
        _chosen = choice.Id;
        _shown = null;
        Refresh(null, _character);
    }

    /// <summary>Plays what is left and may be brought, one after the other, from what the character has now.</summary>
    [RelayCommand(CanExecute = nameof(CanStart))]
    private void Start()
    {
        if (Selected is not { } row || _character is not { } character || _activities is null)
            return;

        character.Play(TargetSteps.Of(row.Choice.Id, row.Name, _next, _activities));
        _shown = null;
        Refresh(null, character);
    }

    /// <summary>Stops its session: what was brought is kept.</summary>
    [RelayCommand(CanExecute = nameof(IsRunning))]
    private void Stop()
    {
        _character?.Bot.Activity?.Stop();
    }

    /// <summary>Forgets the set shown; its session, if one runs, goes on.</summary>
    [RelayCommand]
    private void Remove()
    {
        if (Selected is not { } row)
            return;

        _preferences?.RememberSets(_preferences.Sets.Where(other => other.Id != row.Choice.Id));
        _shown = null;
        Refresh(null, _character);
    }

    /// <summary>Opens the form, empty.</summary>
    [RelayCommand]
    private void Make()
    {
        (_edited, NewName, NewText) = (null, "", "");
        OpenForm();
    }

    /// <summary>Opens the form on the set shown, written as it is read.</summary>
    [RelayCommand]
    private void Edit()
    {
        if (Selected is not { } row)
            return;

        _edited = row.Choice.Id;
        NewName = row.Name;
        NewText = string.Join('\n', row.Choice.Steps.Select(step => step.Kind switch
        {
            TargetKind.Kamas => $"{step.Amount} kamas",
            TargetKind.Level => $"{Localizer["SetLevelWord"]} {step.Amount}",
            TargetKind.Job => $"{(_tables!.Jobs.TryGetJob(step.ThingId, out var job) ? _names!.Text(job.NameId, job.Id) : "")} {step.Amount}",
            _ => step.Amount is 1 ? _names!.Item(step.ThingId) : $"{step.Amount} x {_names!.Item(step.ThingId)}",
        }));
        OpenForm();
    }

    private void OpenForm()
    {
        IsMaking = true;
        ReadText();

        foreach (var row in Rows)
            row.IsSelected = false;
    }

    /// <summary>Closes the form, nothing kept.</summary>
    [RelayCommand]
    private void Cancel()
    {
        IsMaking = false;
        Again();
    }

    partial void OnNewTextChanged(string value)
    {
        ReadText();
    }

    private IReadOnlyList<Target> ReadText()
    {
        if (_tables is null || _names is null)
            return [];

        _reader ??= new SetReader(_tables, _names.Item, _names.Text, Culture);

        var (steps, unknown) = _reader.Read(NewText);

        Unknown = unknown;
        Understood = steps.Count is 0 ? "" : Localizer.Plural("SetUnderstood", steps.Count);

        return steps;
    }

    private bool CanCreate()
    {
        return State is not null && NewName.Trim().Length > 0 && ReadText().Count > 0;
    }

    /// <summary>Keeps the set the form describes; the lines not understood are left out.</summary>
    [RelayCommand(CanExecute = nameof(CanCreate))]
    private void Create()
    {
        if (_character is not { } character || State is not { } state)
            return;

        var before = (_preferences?.Sets ?? []).FirstOrDefault(choice => choice.Id == _edited);

        IsMaking = false;
        Keep(new SetChoice(before?.Id ?? AssetLibrary.NewId(), character.Bot.Key.ToId(), character.Name, state.ServerId, NewName.Trim(), ReadText(), before?.Budget ?? 0));
    }
}
