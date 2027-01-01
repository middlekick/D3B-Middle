using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.App.Controls;
using D3B.App.Hosting;
using D3B.App.Localization;
using D3B.App.ViewModels.Jobs;
using D3B.App.ViewModels.Quests;
using D3B.Bot.Characters;
using D3B.Bot.Prices;
using D3B.Bot.Smithmagic;
using D3B.Data;
using D3B.Data.Texts;
using D3B.Storage.Ledgers;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.App.ViewModels.Smithmagic;

/// <summary>The smithmagic tab: the lines of the equipments carried, their weight, and the runes to put, for good lines or to learn the job (D671).</summary>
internal sealed partial class SmithmagicViewModel : ObservableObject
{
    private const int Fair = 60;
    private const int Good = 80;
    private const int Near = 95;
    private const int Perfect = 100;
    private const int MostAttempts = 50;

    private readonly BotsViewModel _bots;
    private readonly AppPreferences? _preferences;

    // Those of a page without preferences.
    private readonly Dictionary<int, SmithAim> _aims = [];
    private readonly Dictionary<string, long> _budgets = [];

    private GameTables? _tables;
    private SmithmagicNames? _names;
    private GameIcons? _icons;
    private PriceBook? _prices;
    private RuneBook? _runes;
    private RuneLog? _log;
    private OperationBook? _operations;
    private TimeProvider _time = TimeProvider.System;

    // How many runes were seen put, and the items whose budget was said to run out.
    private int? _seen;
    private readonly HashSet<string> _warned = [];
    private bool _isShowing;
    private CultureInfo? _named;
    private CharacterKey? _chosen;
    private (CharacterKey Character, ImmutableSortedDictionary<int, InventoryItem> Inventory, ImmutableSortedDictionary<int, CharacterJob> Jobs, FrozenDictionary<int, long> Prices, CultureInfo Culture, bool IsTraining, (object? Log, int? Operations) Put)? _shown;

    /// <summary>Gets the localizer.</summary>
    public Localizer Localizer { get; }

    /// <summary>Gets the characters connected.</summary>
    public ObservableCollection<QuestCharacterViewModel> Characters { get; } = [];

    /// <summary>Gets the character whose equipments show.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCharacter))]
    public partial BotViewModel? Character { get; private set; }

    /// <summary>Gets the equipments that take runes: the worst lines first, or the highest level the job knows to learn it.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty), nameof(ShowsNothing))]
    public partial IReadOnlyList<SmithmagicItemViewModel> Items { get; private set; } = [];

    /// <summary>Gets the item whose lines show.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelected))]
    public partial SmithmagicItemViewModel? Selected { get; private set; }

    /// <summary>Gets the item's lines.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<SmithmagicLineViewModel> Lines { get; private set; } = [];

    /// <summary>Gets the runes to put, in order.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<SmithmagicStepViewModel> Steps { get; private set; } = [];

    /// <summary>Gets what the runes come to, or why there is none.</summary>
    [ObservableProperty]
    public partial string Summary { get; private set; } = "";

    /// <summary>Gets what the item is worth of its best once the runes passed.</summary>
    [ObservableProperty]
    public partial string AfterText { get; private set; } = "";

    /// <summary>Gets whether the goals are the owner's own, rather than a model's.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsFair), nameof(IsGood), nameof(IsNear), nameof(IsPerfect))]
    public partial bool IsOwn { get; private set; }

    /// <summary>Gets the lines that may be pushed above their most.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<SmithmagicExtraViewModel> Overs { get; private set; } = [];

    /// <summary>Gets the lines the item never has, which a rune may put there.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<SmithmagicExtraViewModel> Exotics { get; private set; } = [];

    /// <summary>Gets the runes put on the item, the last first.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasAttempts))]
    public partial IReadOnlyList<RuneAttemptViewModel> Attempts { get; private set; } = [];

    /// <summary>Gets what the runes put came to.</summary>
    [ObservableProperty]
    public partial string AttemptsText { get; private set; } = "";

    /// <summary>Gets or sets what may be spent in runes on the item, nothing for no limit.</summary>
    [ObservableProperty]
    public partial long? Budget { get; set; }

    /// <summary>Gets what is left of it.</summary>
    [ObservableProperty]
    public partial string BudgetText { get; private set; } = "";

    /// <summary>Gets whether the next rune goes over it.</summary>
    [ObservableProperty]
    public partial bool IsOverBudget { get; private set; }

    /// <summary>Gets what the item's lines weigh.</summary>
    [ObservableProperty]
    public partial string WeightText { get; private set; } = "";

    /// <summary>Gets or sets how far each line goes, from its least to its most, in percent.</summary>
    [ObservableProperty]
    public partial int Percent { get; set; } = Good;

    /// <summary>Gets whether the runes are for the job's experience, rather than for good lines.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBettering), nameof(IsLearning))]
    public partial bool IsTraining { get; private set; }

    /// <summary>Gets whether the tab says what to crush rather than what to put runes on (D690).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBettering), nameof(IsLearning), nameof(IsSmithing), nameof(ShowsNothing))]
    public partial bool IsCrushing { get; private set; }

    /// <summary>Gets the items worth crushing.</summary>
    public CrushViewModel Crush { get; }

    /// <summary>Gets whether the tab says which runes to put.</summary>
    public bool IsSmithing => !IsCrushing;

    /// <summary>Gets whether the tab says how to learn the job.</summary>
    public bool IsLearning => IsTraining && !IsCrushing;

    /// <summary>Gets whether the character carries nothing to put runes on.</summary>
    public bool ShowsNothing => IsEmpty && !IsCrushing;

    /// <summary>Gets whether a fair roll is aimed at.</summary>
    public bool IsFair => Percent is Fair && !IsOwn;

    /// <summary>Gets whether a good roll is aimed at.</summary>
    public bool IsGood => Percent is Good && !IsOwn;

    /// <summary>Gets whether a nearly best roll is aimed at.</summary>
    public bool IsNear => Percent is Near && !IsOwn;

    /// <summary>Gets whether the best roll is aimed at.</summary>
    public bool IsPerfect => Percent is Perfect && !IsOwn;

    /// <summary>Gets whether runes were put on the item.</summary>
    public bool HasAttempts => Attempts.Count > 0;

    /// <summary>Gets whether the runes are for good lines.</summary>
    public bool IsBettering => !IsTraining && !IsCrushing;

    /// <summary>Gets whether a character is connected.</summary>
    public bool HasCharacter => Character is not null;

    /// <summary>Gets whether an item shows.</summary>
    public bool HasSelected => Selected is not null;

    /// <summary>Gets whether no equipment carried takes runes.</summary>
    public bool IsEmpty => Items.Count is 0;

    /// <summary>Initializes a new instance of the <see cref="SmithmagicViewModel"/> class.</summary>
    /// <param name="localizer">The localizer.</param>
    /// <param name="bots">The bots, whose characters carry the equipments.</param>
    /// <param name="preferences">Where the goals and the budgets are kept, or <see langword="null"/> to keep none.</param>
    public SmithmagicViewModel(Localizer localizer, BotsViewModel bots, AppPreferences? preferences = null)
    {
        Localizer = localizer;
        Crush = new CrushViewModel(localizer);
        _bots = bots;
        _preferences = preferences;
    }

    private static string KeyOf(int server, int uid)
    {
        return string.Create(CultureInfo.InvariantCulture, $"{server}:{uid}");
    }

    /// <summary>Says when the next rune goes over an item's budget, whether the tab shows or not (D816).</summary>
    /// <param name="services">The host's services, once it runs.</param>
    /// <param name="toasts">Where it is said.</param>
    public void Watch(IServiceProvider? services, Toasts toasts)
    {
        if ((_log ?? services?.GetService<RuneLog>()) is not { } log)
            return;

        var all = log.All;
        var before = _seen ?? all.Count;

        _seen = all.Count;

        foreach (var attempt in all.Skip(before))
        {
            var key = KeyOf(attempt.ServerId, attempt.Uid);

            if (BudgetOf(key) is not { } budget)
                continue;

            Read(services);

            var spent = Spent(attempt.ServerId, attempt.Uid);

            if (spent + CostOf(attempt) > budget && _warned.Add(key))
                toasts.Alert(new Toast(Localizer.Format("SmithmagicBudgetAlert", _names?.Item(attempt.ItemId) ?? $"#{attempt.ItemId}", Number(spent), Number(budget)), Tone.Warning));
        }
    }

    /// <summary>Reads what changed since: the characters, what they carry, the prices.</summary>
    /// <param name="services">The host's services, once it runs.</param>
    public void Refresh(IServiceProvider? services)
    {
        Read(services);
        ReadCharacters();

        Crush.Refresh(services, Character?.Bot);

        if (_tables is null || _runes is null)
            return;

        if (Character?.Bot is not { } bot)
        {
            _shown = null;
            Items = [];
            Show(null);
            return;
        }

        var state = bot.State;
        var shown = (bot.Key, state.Inventory, state.Jobs, (_prices?.For(state.ServerId) ?? PriceSheet.Empty).Prices, Localizer.Culture, IsTraining, ((object?)_log?.All, _operations?.Version));

        if (_shown is { } before && before.Equals(shown))
            return;

        _shown = shown;
        ReadItems(_tables, _runes, state);
    }

    private void Read(IServiceProvider? services)
    {
        if (services is null || _tables is not null || services.GetService<GameTables>() is not { } tables)
            return;

        _tables = tables;
        _names = new SmithmagicNames(Localizer, tables, services.GetService<GameTexts>());
        _icons = GameIcons.Of(tables);
        _prices = services.GetService<PriceBook>();
        _log = services.GetService<RuneLog>();
        _operations = services.GetService<OperationBook>();
        _time = services.GetService<TimeProvider>() ?? TimeProvider.System;
        _runes = new RuneBook(tables);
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

    private void ReadItems(GameTables tables, RuneBook runes, CharacterState state)
    {
        var rows = new List<(SmithmagicItemViewModel Row, double Quality, int Level, bool IsKnown)>();

        foreach (var stack in state.Inventory.Values)
        {
            if (!runes.Takes(stack) || !tables.Items.TryGetItem(stack.ItemId, out var item) || runes.JobOf(stack.ItemId) is not { } jobId || !tables.Jobs.TryGetJob(jobId, out var job))
                continue;

            var lines = runes.LinesOf(stack);

            if (lines.Count is 0)
                continue;

            var level = state.Jobs.GetValueOrDefault(jobId)?.Level ?? 0;
            var quality = RuneBook.QualityOf(lines);
            var detail = Localizer.Format("SmithmagicItemDetail", item.Level, _names!.Text(job.NameId, jobId), level);

            if (stack.IsWorn)
                detail += " · " + Localizer["SmithmagicWorn"];

            rows.Add((new SmithmagicItemViewModel(stack, _icons?.Item(stack.ItemId), _names.Item(stack.ItemId), detail, quality.ToString("P0", Localizer.Culture), 100 * quality, Show), quality, item.Level, item.Level <= level));
        }

        var uid = Selected?.Item.Uid;

        Items = IsTraining
            ? [.. rows.OrderByDescending(row => row.IsKnown).ThenByDescending(row => row.Level).Select(row => row.Row)]
            : [.. rows.OrderBy(row => row.Quality).Select(row => row.Row)];
        Show(Items.FirstOrDefault(row => row.Item.Uid == uid) ?? (Items.Count > 0 ? Items[0] : null));
    }

    private void Show(SmithmagicItemViewModel? row)
    {
        foreach (var item in Items)
            item.IsSelected = item == row;

        Selected = row;

        if (row is null || _runes is null)
        {
            Lines = [];
            Steps = [];
            Overs = [];
            Exotics = [];
            Attempts = [];
            Summary = "";
            AfterText = "";
            WeightText = "";
            AttemptsText = "";
            BudgetText = "";

            return;
        }

        var culture = Localizer.Culture;
        var lines = _runes.LinesOf(row.Item);

        WeightText = Localizer.Format("SmithmagicWeight", lines.Sum(line => line.Weight).ToString("0.#", culture), lines.Where(line => !line.IsPenalty).Sum(line => line.Max * line.PointWeight).ToString("0.#", culture));
        Plan();
        ReadAttempts();
    }

    // What the owner set for this kind of item, else the model's goals: a line put there by a rune is left as it is.
    private SmithAim AimOf(int itemId, IReadOnlyList<JetLine> lines)
    {
        return OwnOf(itemId) ?? new SmithAim(lines.Where(line => !line.IsPenalty && !line.IsExotic).ToDictionary(line => line.EffectId, line => line.Goal(Percent)), []);
    }

    private SmithAim? OwnOf(int itemId)
    {
        return (_preferences?.Aims ?? _aims).GetValueOrDefault(itemId);
    }

    private long? BudgetOf(string key)
    {
        return (_preferences?.RuneBudgets ?? _budgets).GetValueOrDefault(key) is > 0 and var budget ? budget : null;
    }

    private void Keep(SmithAim? aim)
    {
        if (Selected is not { Item.ItemId: var itemId })
            return;

        if (_preferences is not null)
            _preferences.RememberAim(itemId, aim);
        else if (aim is null)
            _aims.Remove(itemId);
        else
            _aims[itemId] = aim;

        Plan();
    }

    // Sets a line's goal, or leaves the line as it is.
    private void Aim(int effectId, int? goal, bool isFirst = false)
    {
        if (_isShowing || _runes is null || Selected is not { } row)
            return;

        var aim = AimOf(row.Item.ItemId, _runes.LinesOf(row.Item));
        var goals = new Dictionary<int, int>(aim.Goals);

        if (goal is { } value)
            goals[effectId] = value;
        else
            goals.Remove(effectId);

        Keep(new SmithAim(goals, goal is null ? [.. aim.First.Where(id => id != effectId)] : isFirst ? [.. aim.First.Union([effectId])] : aim.First));
    }

    private void Prefer(SmithmagicLineViewModel line)
    {
        if (_runes is null || Selected is not { } row)
            return;

        var aim = AimOf(row.Item.ItemId, _runes.LinesOf(row.Item));

        Keep(aim with { First = line.IsFirst ? [.. aim.First.Where(id => id != line.Line.EffectId)] : [.. aim.First, line.Line.EffectId] });
    }

    private void Plan()
    {
        if (_runes is null || Selected is not { } row)
            return;

        var held = _runes.LinesOf(row.Item);
        var aim = AimOf(row.Item.ItemId, held);

        // An effect wanted that the item never has is a line of its own.
        var lines = held.Concat(aim.Goals.Keys.Where(effect => !held.Any(line => line.EffectId == effect)).Select(_runes.ExoticOf).OfType<JetLine>()).ToList();
        var prices = (_prices?.For(Character?.Bot.State.ServerId ?? 0) ?? PriceSheet.Empty).Prices;
        var plan = IsTraining ? [] : _runes.PlanOf(lines, aim.Goals, aim.First.ToHashSet());

        IsOwn = OwnOf(row.Item.ItemId) is not null;
        ShowLines(lines, aim, plan);
        ShowExtras(lines, aim);

        if (IsTraining)
        {
            var rune = _runes.TrainingOf([.. lines.Where(line => aim.Goals.ContainsKey(line.EffectId))], prices);

            Steps = rune is { } best ? [Step(best, 1, prices, "")] : [];
            Summary = Localizer[rune is null ? "SmithmagicNoTraining" : "SmithmagicTraining"];
            AfterText = "";
            ReadBudget(rune is { } next ? prices.GetValueOrDefault(next.ItemId) : 0, 0);

            return;
        }

        var cost = plan.Sum(step => step.Count * prices.GetValueOrDefault(step.Rune.ItemId));

        Steps = [.. plan.Select((step, index) => Step(step.Rune, step.Count, prices, (index + 1).ToString(Localizer.Culture)))];
        Summary = plan.Count is 0
            ? Localizer["SmithmagicReached"]
            : Localizer.Format("SmithmagicPlan", Number(plan.Sum(step => step.Count)), Number(cost));
        AfterText = plan.Count is 0 ? "" : Localizer.Format("SmithmagicAfter", RuneBook.QualityOf([.. lines.Select(line => line with { Value = line.Value + Added(plan, line.EffectId) })]).ToString("P0", Localizer.Culture));
        ReadBudget(plan.Count > 0 ? prices.GetValueOrDefault(plan[0].Rune.ItemId) : 0, cost);
    }

    private static int Added(IReadOnlyList<(Rune Rune, int Count)> plan, int effectId)
    {
        return plan.Where(step => step.Rune.EffectId == effectId).Sum(step => step.Count * step.Rune.Points);
    }

    private void ShowLines(List<JetLine> lines, SmithAim aim, IReadOnlyList<(Rune Rune, int Count)> plan)
    {
        // The same lines are changed in place: shown anew, they would take a number out of the hands of who types it.
        _isShowing = true;

        if (!Lines.Select(line => line.Line).SequenceEqual(lines) || _named != Localizer.Culture)
        {
            _named = Localizer.Culture;
            Lines =
            [
                .. lines.Select(line => new SmithmagicLineViewModel(line, GoalOf(line), line.IsExotic ? Math.Max(1, line.Value) : line.Goal(Percent))
                {
                    Name = _names!.Effect(line.EffectId),
                    Range = line.IsExotic ? Localizer["SmithmagicExotic"] : line.Min == line.Max ? Number(line.Max) : Localizer.Format("SmithmagicRange", line.Min, line.Max),
                    Aimed = changed => Aim(changed.Line.EffectId, changed.Goal),
                    Preferred = Prefer,
                }),
            ];
        }

        foreach (var line in Lines)
        {
            var added = Added(plan, line.Line.EffectId);

            line.Goal = GoalOf(line.Line);
            line.State = StateOf(line.Line, line.Goal);
            line.After = added > 0 ? Localizer.Format("SmithmagicLineAfter", Number(line.Line.Value + added)) : "";
            line.IsFirst = aim.First.Contains(line.Line.EffectId);
        }

        _isShowing = false;

        int? GoalOf(JetLine line)
        {
            return aim.Goals.TryGetValue(line.EffectId, out var goal) ? goal : null;
        }
    }

    private void ShowExtras(List<JetLine> lines, SmithAim aim)
    {
        var smallest = _runes!.Smallest();

        Overs = [.. lines.Where(line => !line.IsPenalty && !line.IsExotic && aim.Goals.GetValueOrDefault(line.EffectId) <= line.Max).SelectMany(line => smallest.Where(rune => rune.EffectId == line.EffectId)).Select(rune => Extra(rune, lines.First(line => line.EffectId == rune.EffectId).Max + rune.Points))];
        Exotics = [.. smallest.Where(rune => !lines.Exists(line => line.EffectId == rune.EffectId)).Select(rune => Extra(rune, rune.Points))];

        SmithmagicExtraViewModel Extra(Rune rune, int goal)
        {
            return new SmithmagicExtraViewModel($"+{rune.Points} {_names!.Effect(rune.EffectId)}", new RelayCommand(() => Aim(rune.EffectId, goal, true)));
        }
    }

    private double CostOf(RuneAttempt attempt)
    {
        var paid = _prices is null ? null : new PaidPrices(_operations, _prices).Of(attempt.ServerId, attempt.RuneId, attempt.At);

        return paid?.Price ?? attempt.Price;
    }

    private double Spent(int server, int uid)
    {
        return (_log?.All ?? []).Where(attempt => attempt.ServerId == server && attempt.Uid == uid).Sum(CostOf);
    }

    private void ReadAttempts()
    {
        if (Selected is not { } row || Character?.Bot.State.ServerId is not { } server)
            return;

        var put = (_log?.All ?? []).Where(attempt => attempt.ServerId == server && attempt.Uid == row.Item.Uid).Select(attempt => (Attempt: attempt, Cost: CostOf(attempt), HasPassed: attempt.Changes().Any(line => line.Change > 0))).ToList();
        var now = _time.GetUtcNow();

        Attempts =
        [
            .. put.AsEnumerable().Reverse().Take(MostAttempts).Select(one => new RuneAttemptViewModel(
                _icons?.Item(one.Attempt.RuneId),
                one.Attempt.RuneId is 0 ? Localizer["SmithmagicRuneUnknown"] : _names!.Item(one.Attempt.RuneId),
                one.Attempt.Changes() is { Count: > 0 } changes ? string.Join(" · ", changes.Select(line => line.Change.ToString("+#,0;-#,0", Localizer.Culture) + " " + _names!.Effect(line.EffectId))) : Localizer["SmithmagicNothing"],
                Ago.Of(Localizer, "Ago", one.Attempt.At, now),
                one.Cost > 0 ? Localizer.Format("PricesKamas", Number(one.Cost)) : Localizer["SmithmagicPriceUnknown"],
                one.HasPassed)),
        ];
        AttemptsText = put.Count is 0 ? Localizer["SmithmagicNoAttempt"] : Localizer.Plural("SmithmagicAttempts", put.Count) + " · " + Localizer.Format("SmithmagicAttemptsSum", Number(put.Count(one => one.HasPassed)), Number(put.Sum(one => one.Cost)));
    }

    private void ReadBudget(long next, long cost)
    {
        if (Selected is not { } row || Character?.Bot.State.ServerId is not { } server)
            return;

        _isShowing = true;
        Budget = BudgetOf(KeyOf(server, row.Item.Uid));
        _isShowing = false;

        var spent = Spent(server, row.Item.Uid);
        var left = (Budget ?? 0) - spent;

        IsOverBudget = Budget is not null && spent + next > Budget;
        BudgetText = Budget is null ? Localizer.Format("SmithmagicBudgetNone", Number(spent))
            : left <= 0 ? Localizer.Format("SmithmagicBudgetGone", Number(spent))
            : Localizer.Format("SmithmagicBudgetLeft", Number(spent), Number(left)) + (IsOverBudget ? " " + Localizer.Format("SmithmagicBudgetNext", Number(next)) : cost > left ? " " + Localizer["SmithmagicBudgetShort"] : "");
    }

    private string Number(double value)
    {
        return Math.Round(value).ToString("N0", Localizer.Culture);
    }

    private SmithmagicStepViewModel Step(Rune rune, int count, FrozenDictionary<int, long> prices, string order)
    {
        var culture = Localizer.Culture;
        var price = prices.GetValueOrDefault(rune.ItemId);

        return new SmithmagicStepViewModel(
            _icons?.Item(rune.ItemId),
            $"{count.ToString("N0", culture)} × {_names!.Item(rune.ItemId)}",
            Localizer.Format("SmithmagicRune", rune.Points, _names!.Effect(rune.EffectId), rune.Weight.ToString("0.#", culture)),
            price > 0 ? Localizer.Format("PricesKamas", (price * count).ToString("N0", culture)) : "")
        {
            Order = order,
        };
    }

    private void ShowCharacter(BotViewModel bot)
    {
        _chosen = bot.Bot.Key;
        Characters.Clear();
        Refresh(null);
    }

    // What a line needs, said rather than left to work out (D689).
    private string StateOf(JetLine line, int? goal)
    {
        return line.IsPenalty ? Localizer["SmithmagicStatePenalty"]
            : goal is not { } wanted ? Localizer["SmithmagicStateLeft"]
            : wanted > line.Value ? Localizer.Format("SmithmagicStateMissing", Number(wanted - line.Value))
            : Localizer[line.Value >= line.Max && !line.IsExotic ? "SmithmagicStateBest" : "SmithmagicStateReached"];
    }

    partial void OnPercentChanged(int value)
    {
        OnPropertyChanged(nameof(IsFair));
        OnPropertyChanged(nameof(IsGood));
        OnPropertyChanged(nameof(IsNear));
        OnPropertyChanged(nameof(IsPerfect));
        Keep(null);
    }

    partial void OnBudgetChanged(long? value)
    {
        if (_isShowing || Selected is not { } row || Character?.Bot.State.ServerId is not { } server)
            return;

        var key = KeyOf(server, row.Item.Uid);

        _warned.Remove(key);

        if (_preferences is not null)
            _preferences.RememberRuneBudget(key, value ?? 0);
        else
            _budgets[key] = value ?? 0;

        Plan();
    }

    // A model forgets the goals the owner set for this kind of item.
    [RelayCommand]
    private void Aim(int percent)
    {
        if (Percent == percent)
            Keep(null);

        Percent = percent;
    }

    [RelayCommand]
    private void ShowCrushing()
    {
        IsCrushing = true;
        Crush.Refresh(null, Character?.Bot);
    }

    [RelayCommand]
    private void ShowTraining(bool training)
    {
        IsCrushing = false;
        IsTraining = training;
        Refresh(null);
    }
}
