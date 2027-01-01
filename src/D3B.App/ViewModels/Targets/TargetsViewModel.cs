using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.App.Hosting;
using D3B.App.Localization;
using D3B.App.ViewModels.Dofus;
using D3B.App.ViewModels.Jobs;
using D3B.App.ViewModels.Prices;
using D3B.Bot.Activities;
using D3B.Bot.Banks;
using D3B.Bot.Characters;
using D3B.Bot.Crafting;
using D3B.Bot.Ledgers;
using D3B.Bot.Prices;
using D3B.Bot.Quests;
using D3B.Bot.Stocks;
using D3B.Data;
using D3B.Data.Maps;
using D3B.Data.Texts;
using D3B.Data.World;
using D3B.Storage.Runs;
using D3B.Storage.Stocks;
using D3B.Studio.Assets;
using D3B.Studio.Targets;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.App.ViewModels.Targets;

/// <summary>The results asked for: each one's sheet, what brings it, what stops it, and its run (D824, D825).</summary>
internal sealed partial class TargetsViewModel : ObservableObject
{
    private readonly AppPreferences? _preferences;
    private readonly BotsViewModel _bots;
    private readonly Dictionary<(int ItemId, CraftSource Source), bool> _gives = [];

    private GameTables? _tables;
    private ItemOrigins? _names;
    private GameIcons? _icons;
    private GameTextFormatter? _says;
    private PriceBook? _prices;
    private BankLedger? _banks;
    private CraftMeans? _means;
    private CraftBook? _crafts;
    private StockGuard? _guard;
    private StockRuleBook? _rules;
    private RunBook? _runs;
    private SpendingGate? _gate;
    private AssetLibrary? _assets;
    private ActivityCatalog? _activities;
    private FarmEstimator? _estimator;
    private QuestBook? _quests;
    private BotViewModel? _character;
    private TargetOffer? _offer;
    private object? _mastered;
    private object? _shown;
    private string? _chosen;
    private bool _filling;

    /// <summary>Gets the texts of the app.</summary>
    public Localizer Localizer { get; }

    /// <summary>Gets the results: the character's, or every one while none is connected.</summary>
    public ObservableCollection<TargetRowViewModel> Rows { get; } = [];

    /// <summary>Gets the result shown.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSheet), nameof(IsEmpty))]
    public partial TargetRowViewModel? Selected { get; private set; }

    /// <summary>Gets what the result asks for first, and whether it is there.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<DofusAskViewModel> Asks { get; private set; } = [];

    /// <summary>Gets the ways to have it, the one advised first.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasOffers))]
    public partial IReadOnlyList<TargetOfferViewModel> Offers { get; private set; } = [];

    /// <summary>Gets what the bot will do, in order.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<string> Steps { get; private set; } = [];

    /// <summary>Gets what was expected, then what its sessions took.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPlan))]
    public partial IReadOnlyList<string> Plan { get; private set; } = [];

    /// <summary>Gets how far each character of a result shared is, all of them first.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsShared))]
    public partial IReadOnlyList<string> Parts { get; private set; } = [];

    /// <summary>Gets what keeps it from starting, or what ended its last session.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasBlock))]
    public partial string Block { get; private set; } = "";

    /// <summary>Gets or sets the most kamas a start may spend.</summary>
    [ObservableProperty]
    public partial decimal? Budget { get; set; }

    /// <summary>Gets whether the way chosen buys something.</summary>
    [ObservableProperty]
    public partial bool IsBuying { get; private set; }

    /// <summary>Gets what the button that starts it says.</summary>
    [ObservableProperty]
    public partial string StartText { get; private set; } = "";

    /// <summary>Gets whether it may start.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StartCommand))]
    public partial bool CanStart { get; private set; }

    /// <summary>Gets whether it is being played.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StopCommand))]
    public partial bool IsRunning { get; private set; }

    /// <summary>Gets whether a result is shown.</summary>
    public bool IsSheet => Selected is not null && !IsMaking;

    /// <summary>Gets whether nothing was asked for yet.</summary>
    public bool IsEmpty => Selected is null && !IsMaking;

    /// <summary>Gets whether anything brings the result.</summary>
    public bool HasOffers => Offers.Count > 0;

    /// <summary>Gets whether it was started once.</summary>
    public bool HasPlan => Plan.Count > 0;

    /// <summary>Gets whether it is shared between characters.</summary>
    public bool IsShared => Parts.Count > 0;

    /// <summary>Gets whether something stops it.</summary>
    public bool HasBlock => Block.Length > 0;

    private CharacterState? State => _character?.Bot.State;

    private CultureInfo Culture => Localizer.Culture;

    /// <summary>Initializes a new instance of the <see cref="TargetsViewModel"/> class.</summary>
    /// <param name="localizer">The texts.</param>
    /// <param name="bots">The bots, among which a result may be shared.</param>
    /// <param name="preferences">Where the results are kept.</param>
    public TargetsViewModel(Localizer localizer, BotsViewModel bots, AppPreferences? preferences)
    {
        Localizer = localizer;
        _bots = bots;
        _preferences = preferences;
    }

    /// <summary>Reads the game again, and the character's results as something they are drawn from moves.</summary>
    /// <param name="services">The host's services; <see langword="null"/> while it does not run.</param>
    /// <param name="character">The character shown, if one is connected.</param>
    public void Refresh(IServiceProvider? services, BotViewModel? character)
    {
        if (services is not null && _tables is null && services.GetService<GameTables>() is { } tables)
        {
            var texts = services.GetService<GameTexts>();
            var world = services.GetService<GameWorld>();

            _tables = tables;
            _estimator = services.GetService<GameMaps>() is null ? null : services.GetService<FarmEstimator>();
            _names = new ItemOrigins(Localizer, tables, texts, world, _estimator);
            _icons = GameIcons.Of(tables);
            _says = new GameTextFormatter(Localizer, world, texts, tables);
            _prices = services.GetService<PriceBook>();
            _banks = services.GetService<BankLedger>();
            _means = services.GetService<GameMaps>() is null ? null : services.GetService<CraftMeans>();
            _crafts = services.GetService<CraftBook>();
            _guard = services.GetService<StockGuard>();
            _rules = services.GetService<StockRuleBook>();
            _runs = services.GetService<RunBook>();
            _gate = services.GetService<SpendingGate>();
            _assets = services.GetService<AssetLibrary>();
            _activities = services.GetService<ActivityCatalog>();
            _quests = services.GetService<QuestBook>();
        }

        _character = character;

        if (_tables is null)
            return;

        var state = State;
        var shown = ((character, character?.IsActivityRunning, character?.Error, Culture), (state?.Inventory, state?.Jobs, state?.Level, state?.Kamas, Bank(state)), (_runs?.Version, _prices?.For(state?.ServerId ?? 0), _guard?.Version), (_chosen, _preferences?.Targets, _gate?.Today, _gate?.PerDay, _gate?.PerSession));

        if (!shown.Equals(_shown))
        {
            _shown = shown;
            Read();
        }

        // The others' bags move without the character's: read each time, they are few.
        ReadParts();
        ReadSharers();
    }

    private KnownBank? Bank(CharacterState? state)
    {
        return state is not null && _banks is not null && _banks.TryGet(state.Key.AccountId, state.ServerId, out var bank) ? bank : null;
    }

    private string Number(long number)
    {
        return number.ToString("N0", Culture);
    }

    private void Read()
    {
        if (!Equals(_mastered, (_character?.Bot.Key, State?.Jobs)))
        {
            _mastered = (_character?.Bot.Key, State?.Jobs);
            _gives.Clear();
        }

        var id = _character?.Bot.Key.ToId();
        var mine = (_preferences?.Targets ?? []).Where(choice => id is null || choice.Character == id).ToList();

        if (!mine.SequenceEqual(Rows.Select(row => row.Choice)))
        {
            Rows.Clear();

            foreach (var choice in mine)
                Rows.Add(new TargetRowViewModel(choice, Show));
        }

        foreach (var row in Rows)
        {
            var (had, text) = ProgressOf(row.Choice.Target, State);

            row.IsReached = State is not null && had >= row.Choice.Target.Amount;
            row.Standing = State is null ? row.Choice.Player : row.IsReached ? Localizer["TargetReached"] : text;
            row.Share = State is null ? 0 : Math.Min(100, 100.0 * had / row.Choice.Target.Amount);
        }

        Selected = Rows.FirstOrDefault(row => row.Choice.Target.Id == _chosen) ?? Rows.FirstOrDefault();

        foreach (var row in Rows)
            row.IsSelected = row == Selected && !IsMaking;

        ReadSheet();
        ReadMaking();
    }

    // A stock is what the bank holds; the bags count beside it, and go there at the end.
    private (long Had, string Text) ProgressOf(Target target, CharacterState? state)
    {
        var had = TargetProgress.Of(target, state, Bank(state));

        return (had, $"{Number(had)} / {Number(target.Amount)}");
    }

    private long LeftOf(Target target)
    {
        return target.IsItem ? Math.Max(0, target.Amount - TargetProgress.Bags(target.ThingId, State) - (Bank(State)?.Items.GetValueOrDefault(target.ThingId) ?? 0)) : 0;
    }

    // Each has its own part, counted in its own bags and bank; what one has too many makes up for no other's.
    private void ReadParts()
    {
        var parts = new List<string>();

        if (Selected?.Choice is { Group: { } group })
        {
            var shared = (_preferences?.Targets ?? []).Where(choice => choice.Group == group)
                .Select(choice => (Choice: choice, State: _bots.Items.FirstOrDefault(bot => bot.IsConnected && bot.Bot.Key.ToId() == choice.Character)?.Bot.State)).ToList();

            parts.Add(Localizer.Format("TargetTogether", Number(shared.Sum(part => Math.Min(part.Choice.Target.Amount, ProgressOf(part.Choice.Target, part.State).Had))), Number(shared.Sum(part => (long)part.Choice.Target.Amount))));
            parts.AddRange(shared.Select(part => Localizer.Format("TargetPart", part.Choice.Player, part.State is null ? Localizer["TargetPartAway"] : ProgressOf(part.Choice.Target, part.State).Text)));
        }

        if (!parts.SequenceEqual(Parts))
            Parts = parts;
    }

    /// <summary>Gets the ways to a result, the one advised first.</summary>
    /// <param name="target">The result.</param>
    /// <returns>The ways; none when nothing brings it.</returns>
    public IReadOnlyList<TargetOffer> OffersFor(Target target)
    {
        if (State is not { } state || _tables is not { } tables)
            return [];

        var prices = (_prices?.For(state.ServerId) ?? PriceSheet.Empty).Prices;
        var runs = (_runs?.Runs ?? []).Where(run => run.AccountId == state.Key.AccountId && run.CharacterId == state.Key.CharacterId).ToList();
        var crafts = new CraftReckoner(tables, prices, state, _guard, _crafts, Gives, new Dictionary<int, double>());

        return new TargetReckoner(tables, crafts, _estimator, prices, Gives, runs, [.. (_assets?.OfType<ProfileAsset>() ?? []).Select(profile => (profile.Id, profile.Name))], _quests?.Times ?? new QuestTimes()).OffersFor(target, state, LeftOf(target));
    }

    private bool Gives(int itemId, CraftSource source)
    {
        if (!_gives.TryGetValue((itemId, source), out var gives))
            _gives[(itemId, source)] = gives = _means is not null && (source is CraftSource.Harvest ? State is { } state && _means.MayHarvest(state, itemId) : source is CraftSource.Fight && _means.MayFight(itemId));

        return gives;
    }

    private void ReadSheet()
    {
        if (Selected is not { } row)
        {
            (Asks, Offers, Steps, Plan, Block, IsBuying, CanStart, IsRunning) = ([], [], [], [], "", false, false, false);

            return;
        }

        var target = row.Choice.Target;
        var offers = OffersFor(target);

        _offer = offers.FirstOrDefault(offer => offer.Is(target)) ?? (offers.Count > 0 ? offers[0] : null);
        _filling = true;
        Budget = target.Budget;
        _filling = false;
        IsBuying = _offer?.Buys is true;
        Offers = [.. offers.Select((offer, index) => new TargetOfferViewModel(RankOf(offer, index), NameOf(offer, target), TimeOf(offer, target), CostOf(offer, target), HandOf(target), offer == _offer, new RelayCommand(() => Change(row.Choice with { Target = Set(target, offer) }))))];
        Steps = _offer is null || row.IsReached ? [] : StepsOf(_offer, target);
        Asks = AsksOf(row.Choice, _offer);

        // The last played comes first.
        var last = (_runs?.Runs ?? []).FirstOrDefault(run => run.Title == row.Name && run.CharacterId == State?.Key.CharacterId && run.EndedAt is not null);

        IsRunning = _character is { IsActivityRunning: true } && _character.Bot.Activity?.Title == row.Name;
        StartText = Localizer[last is null ? "TargetStart" : "TargetResume"];
        Plan = PlanOf(row);
        Block = IsRunning || row.IsReached ? "" : BlockOf(target, _offer, last);
        CanStart = State is not null && !row.IsReached && _offer is not null && !_character!.IsActivityRunning && (_offer.Way is not TargetWay.Buy || MaySpend(target));
    }

    /// <summary>Sets a result to a way.</summary>
    /// <param name="target">The result.</param>
    /// <param name="offer">The way.</param>
    /// <returns>The result, its budget kept.</returns>
    public static Target Set(Target target, TargetOffer offer)
    {
        return target with { Way = offer.Way, Profile = offer.Profile?.Id, Pace = offer.Pace };
    }

    // The least to pay comes first: it is the one advised, for nothing is spent without being asked for.
    private string RankOf(TargetOffer offer, int index)
    {
        var strategies = offer.Strategies;

        if (strategies.HasFlag(TargetStrategies.Cheapest) && strategies.HasFlag(TargetStrategies.Fastest))
            strategies &= ~TargetStrategies.Balanced;

        var said = Enum.GetValues<TargetStrategies>().Where(each => each is not TargetStrategies.None && strategies.HasFlag(each)).Select(each => Localizer[$"TargetStrategy{each}"]).ToList();

        return string.Join(" · ", (index is 0 ? [Localizer["TargetAdvised"]] : Array.Empty<string>()).Concat(said).DefaultIfEmpty(Localizer["TargetOther"]));
    }

    private string HandOf(Target target)
    {
        return Localizer[target.Kind is TargetKind.Kamas ? "TargetHandSell" : target.IsItem && Bank(State) is null ? "TargetHandBank" : "TargetHandNone"];
    }

    // Every session of its name since it was first started this way, the one running too.
    private IReadOnlyList<string> PlanOf(TargetRowViewModel row)
    {
        if (row.Choice.Plan is not { } plan || State is not { } state)
            return [];

        var runs = (_runs?.Runs ?? []).Where(run => run.Title == row.Name && run.AccountId == state.Key.AccountId && run.CharacterId == state.Key.CharacterId && run.StoppedAt >= plan.At).ToList();
        var expected = plan is { Least: { } least, Most: { } most } ? Between(TimeSpan.FromSeconds(least), TimeSpan.FromSeconds(most)) : Localizer["TargetPlanUnknown"];

        return
        [
            Localizer.Format("TargetPlanned", plan.Way, expected, Number(plan.Cost)),
            runs.Count is 0 ? Localizer["TargetActualNone"] : Localizer.Format(row.IsReached ? "TargetActualDone" : "TargetActual", Span(TimeSpan.FromTicks(runs.Sum(run => (run.StoppedAt - run.StartedAt).Ticks))), Localizer.Plural("TargetSessions", runs.Count), Number(runs.Sum(run => run.Costs))),
        ];
    }

    private bool MaySpend(Target target)
    {
        return target.Budget > 0 && State is { } state && _gate?.LeftFor(state.Key, 0) > 0;
    }

    private string ThingOf(Target target)
    {
        return target.Kind is TargetKind.Job ? _tables!.Jobs.TryGetJob(target.ThingId, out var job) ? _names!.Name(job.NameId, job.Id) : $"#{target.ThingId}" : _names!.ItemName(target.ThingId);
    }

    /// <summary>Names a way.</summary>
    /// <param name="offer">The way.</param>
    /// <param name="target">The result it is for.</param>
    /// <returns>Its name.</returns>
    public string NameOf(TargetOffer offer, Target target)
    {
        return offer.Way switch
        {
            TargetWay.Profile => Localizer.Format("TargetWayProfile", offer.Profile!.Value.Name),
            TargetWay.Harvest => Localizer.Format(target.IsItem ? "TargetWayHarvest" : "TargetWayHarvestJob", ThingOf(target)),
            TargetWay.Craft => Localizer.Format("TargetWayCraft", ThingOf(target), Localizer[$"TargetPace{offer.Pace}"]),
            TargetWay.Buy => Localizer.Format("TargetWayBuy", ThingOf(target)),
            _ => target.IsItem ? Localizer.Format("TargetWayFight", ThingOf(target)) : Localizer["TargetWayFightLevel"],
        };
    }

    private string TimeOf(TargetOffer offer, Target target)
    {
        if (offer.Way is TargetWay.Buy)
            return Localizer["TargetTimeTrip"];

        if (offer.Time is not { } time)
            return Localizer[target.Kind is TargetKind.Level ? "TargetTimeLevel" : "TargetTimeUnknown"];

        return Between(time.Least, time.Most) + " · " + Localizer[offer.Trust is { } trust ? $"ZoneTrust{trust}" : "TargetTimeReckoned"];
    }

    private string Between(TimeSpan least, TimeSpan most)
    {
        var (from, to) = (Span(least), Span(most));

        return from == to ? Localizer.Format("TargetTimeAbout", to) : Localizer.Format("TargetTimeBetween", from, to);
    }

    private string Span(TimeSpan time)
    {
        return time.TotalHours >= 1 ? Localizer.Format("JobsHours", (int)time.TotalHours, time.Minutes) : Localizer.Format("JobsMinutes", Math.Max(1, (int)Math.Ceiling(time.TotalMinutes)));
    }

    /// <summary>Says what a way costs.</summary>
    /// <param name="offer">The way.</param>
    /// <param name="target">The result it is for.</param>
    /// <returns>The cost, and whether some prices are missing.</returns>
    public string CostOf(TargetOffer offer, Target target)
    {
        if (!offer.Buys)
            return Localizer[target.Kind is TargetKind.Kamas ? "TargetCostKamas" : "TargetCostFree"];

        return Localizer.Format("TargetCost", Number(offer.Cost)) + (offer.IsCostPartial ? " · " + Localizer["TargetCostPartial"] : "");
    }

    private List<string> StepsOf(TargetOffer offer, Target target)
    {
        var steps = new List<string>();

        if (!target.IsItem || LeftOf(target) > 0)
            steps.Add(Localizer.Format(offer.Way is TargetWay.Buy or TargetWay.Craft ? "TargetStepOnce" : "TargetStepUntil", NameOf(offer, target), target.IsItem ? Localizer.Format("TargetUntilItem", Number(target.Amount)) : target.Kind is TargetKind.Kamas ? Localizer.Format("TargetUntilKamas", Number(target.Amount)) : Localizer.Format("TargetUntilLevel", target.Amount)));

        if (target.Kind is TargetKind.Stock)
            steps.Add(Localizer["TargetStepBank"]);

        return [.. steps.Select((step, index) => $"{index + 1}. {step}")];
    }

    private List<DofusAskViewModel> AsksOf(TargetChoice choice, TargetOffer? offer)
    {
        var target = choice.Target;
        var asks = new List<DofusAskViewModel> { Ask(Localizer.Format("TargetAskCharacter", choice.Player), State is not null) };

        if (State is not { } state)
            return asks;

        if (target.IsItem)
        {
            var bank = Bank(state);

            asks.Add(Ask(bank is null ? Localizer["TargetAskBankNever"] : Localizer.Format("TargetAskBank", bank.At.ToLocalTime().ToString("g", Culture)), bank is not null));
        }

        if (offer?.Buys is true)
        {
            asks.Add(Ask(Localizer["TargetAskBudget"], target.Budget > 0));
            asks.Add(Ask(Localizer["TargetAskLimits"], _gate?.LeftFor(state.Key, 0) > 0));
        }

        if (choice.HasRule)
            asks.Add(Ask(Localizer.Format("TargetAskRule", Number(WholeOf(choice, _preferences?.Targets ?? []))), true));

        return asks;
    }

    private static long WholeOf(TargetChoice choice, IReadOnlyList<TargetChoice> all)
    {
        return choice.Group is { } group ? all.Where(other => other.Group == group).Sum(other => (long)other.Target.Amount) : choice.Target.Amount;
    }

    private static DofusAskViewModel Ask(string text, bool isMet)
    {
        return new DofusAskViewModel(text, isMet, !isMet);
    }

    private string BlockOf(Target target, TargetOffer? offer, RunRecord? last)
    {
        if (State is null)
            return "";

        if (_character?.Error is { Length: > 0 } error)
            return error;

        if (offer is null)
        {
            return Localizer[target.Kind switch
            {
                TargetKind.Kamas => "TargetNoWayKamas",
                TargetKind.Job => "TargetNoWayJob",
                _ => "TargetNoWayItem",
            }] + (target.IsItem && _names!.Of(target.ThingId).Text is { Length: > 0 } origin ? " " + origin : "");
        }

        if (offer.Way is TargetWay.Buy && !MaySpend(target))
            return Localizer["TargetNoBudget"];

        return last is null ? "" : Localizer.Format("TargetLast", last.StoppedAt.ToLocalTime().ToString("g", Culture), last.Reasons.Count > 0 ? string.Join(" ", last.Reasons.Select(reason => _says!.Say(reason.Text))) : Localizer["TargetLastShort"]);
    }

    private void Show(TargetRowViewModel row)
    {
        IsMaking = false;
        _chosen = row.Choice.Target.Id;
        _shown = null;
        Refresh(null, _character);
    }

    private void Change(TargetChoice choice)
    {
        _preferences?.RememberTargets(_preferences.Targets.Select(other => other.Target.Id == choice.Target.Id ? choice : other));
        _chosen = choice.Target.Id;
        _shown = null;
        Refresh(null, _character);
    }

    partial void OnBudgetChanged(decimal? value)
    {
        if (!_filling && Selected is { } row)
            Change(row.Choice with { Target = row.Choice.Target with { Budget = (int)Math.Clamp(value ?? 0, 0, int.MaxValue) } });
    }

    /// <summary>Plays the result shown, from what the character has now.</summary>
    [RelayCommand(CanExecute = nameof(CanStart))]
    private void Start()
    {
        if (Selected is not { } row || _character is not { } character || _offer is not { } offer || _activities is null)
            return;

        var target = Set(row.Choice.Target, offer);
        var way = NameOf(offer, target);

        // Taken up again the same way, it is still what was first expected that is compared.
        if (row.Choice.Plan?.Way != way)
            _preferences?.RememberTargets(_preferences.Targets.Select(other => other.Target.Id == target.Id ? row.Choice with { Target = target, Plan = new TargetPlan(character.Bot.Time.GetUtcNow(), way, (long?)offer.Time?.Least.TotalSeconds, (long?)offer.Time?.Most.TotalSeconds, offer.Cost) } : other));

        character.Play(TargetSteps.Of(target, row.Name, (int)Math.Min(int.MaxValue, LeftOf(target)), _activities));
        _shown = null;
        Refresh(null, character);
    }

    /// <summary>Stops the result's session: what was brought is kept.</summary>
    [RelayCommand(CanExecute = nameof(IsRunning))]
    private void Stop()
    {
        _character?.Bot.Activity?.Stop();
    }

    /// <summary>Forgets the result shown, and the rule of the stock made with it; its session, if one runs, goes on.</summary>
    [RelayCommand]
    private async Task RemoveAsync()
    {
        if (Selected is not { } row)
            return;

        var choice = row.Choice;
        var before = _preferences?.Targets ?? [];

        _preferences?.RememberTargets(_preferences.Targets.Where(other => other.Target.Id != choice.Target.Id));
        _shown = null;
        Refresh(null, _character);

        if (choice.HasRule && _rules is not null && _guard?.Rules.FirstOrDefault(rule => rule.Kind is StockRuleKind.Keep && rule.ItemId == choice.Target.ThingId && rule.ServerId == choice.Server && rule.Quantity == WholeOf(choice, before)) is { } made)
            await _rules.RemoveAsync(made.Id);
    }
}
