using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.App.Hosting;
using D3B.App.Localization;
using D3B.App.ViewModels.Prices;
using D3B.App.ViewModels.Quests;
using D3B.App.ViewModels.Studio;
using D3B.Bot.Auctions;
using D3B.Bot.Characters;
using D3B.Bot.Crafting;
using D3B.Bot.Prices;
using D3B.Bot.Settings;
using D3B.Bot.Smithmagic;
using D3B.Bot.Stocks;
using D3B.Data;
using D3B.Data.Jobs;
using D3B.Data.Maps;
using D3B.Data.Texts;
using D3B.Storage.Ledgers;
using D3B.Storage.Runs;
using D3B.Storage.Stocks;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.App.ViewModels.Jobs;

/// <summary>The professions: how far each is, the ways to its next level, a craft's tree and strategies, what to buy and what lies idle (D786 to D790).</summary>
internal sealed partial class JobsViewModel : ObservableObject
{
    private const int MostRecipes = 200;
    private const int MostHarvests = 3;
    private const int MostCrafts = 12;
    private const int MostIdle = 100;
    private const int MostPast = 5;

    // Under it, a session says little of an hour's harvest.
    private static readonly TimeSpan _shortest = TimeSpan.FromMinutes(10);

    private readonly BotsViewModel _bots;
    private readonly ProfilesViewModel _profiles;
    private readonly AppPreferences? _preferences;
    private readonly Dictionary<string, int> _goals = [];
    private readonly Dictionary<(int ItemId, CraftSource Source), bool> _gives = [];

    private GameTables? _tables;
    private ItemOrigins? _names;
    private GameIcons? _icons;
    private PriceBook? _prices;
    private CraftMeans? _means;
    private CraftBook? _crafts;
    private StockGuard? _guard;
    private StockBook? _stocks;
    private StockRuleBook? _rules;
    private RunBook? _runs;
    private OperationBook? _operations;
    private CrushBook? _crushes;
    private RuneBook? _runes;
    private TimeProvider _time = TimeProvider.System;
    private CraftReckoner? _reckoner;
    private CharacterKey? _chosen;
    private object? _mastered;
    private object? _shown;
    private bool _filling;
    private CraftReckoning? _reckoned;

    /// <summary>Gets the app's texts.</summary>
    public Localizer Localizer { get; }

    /// <summary>Gets the connected characters.</summary>
    public ObservableCollection<QuestCharacterViewModel> Characters { get; } = [];

    /// <summary>Gets the character whose professions show.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCharacter))]
    public partial BotViewModel? Character { get; private set; }

    /// <summary>Gets what shows.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsJobs), nameof(IsCraft), nameof(IsShopping), nameof(IsIdle))]
    public partial JobsTab Tab { get; private set; }

    /// <summary>Gets the professions, the highest first.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<JobRowViewModel> Jobs { get; private set; } = [];

    /// <summary>Gets the profession shown.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasJob))]
    public partial JobRowViewModel? Job { get; private set; }

    /// <summary>Gets or sets the level wanted for the profession shown.</summary>
    [ObservableProperty]
    public partial decimal? Goal { get; set; }

    /// <summary>Gets what is left to the level wanted.</summary>
    [ObservableProperty]
    public partial string GoalText { get; private set; } = "";

    /// <summary>Gets the ways to the next level, the harvests first, then the crafts from the cheapest.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<JobWayViewModel> Ways { get; private set; } = [];

    /// <summary>Gets what the ways' experience rests on, or why there is none.</summary>
    [ObservableProperty]
    public partial string WaysNote { get; private set; } = "";

    /// <summary>Gets or sets the text the recipes are searched by.</summary>
    [ObservableProperty]
    public partial string Query { get; set; } = "";

    /// <summary>Gets or sets whether only what the character can craft shows.</summary>
    [ObservableProperty]
    public partial bool OnlyMine { get; set; } = true;

    /// <summary>Gets the professions whose recipes may show.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<PriceChoiceViewModel> Crafters { get; private set; } = [];

    /// <summary>Gets or sets the profession whose recipes show.</summary>
    [ObservableProperty]
    public partial PriceChoiceViewModel? Crafter { get; set; }

    /// <summary>Gets the recipes, what leaves the most first.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoRecipe))]
    public partial IReadOnlyList<RecipeRowViewModel> Recipes { get; private set; } = [];

    /// <summary>Gets the item whose craft shows.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRecipe))]
    public partial RecipeRowViewModel? Recipe { get; private set; }

    /// <summary>Gets or sets how many are to be crafted.</summary>
    [ObservableProperty]
    public partial decimal? Amount { get; set; } = 1;

    /// <summary>Gets the strategy shown.</summary>
    [ObservableProperty]
    public partial CraftPace Pace { get; private set; }

    /// <summary>Gets the strategies.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<StrategyViewModel> Strategies { get; private set; } = [];

    /// <summary>Gets the tree of the strategy shown.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<IngredientViewModel> Tree { get; private set; } = [];

    /// <summary>Gets what each use of the ingredients leaves.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<OutcomeViewModel> Outcomes { get; private set; } = [];

    /// <summary>Gets the last crafts of the item: what they were to cost, and did.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPast))]
    public partial IReadOnlyList<StuffRowViewModel> Past { get; private set; } = [];

    /// <summary>Gets what keeps the character from the craft, empty when nothing does.</summary>
    [ObservableProperty]
    public partial string Barred { get; private set; } = "";

    /// <summary>Gets what the last reservation or profile did.</summary>
    [ObservableProperty]
    public partial string Done { get; private set; } = "";

    /// <summary>Gets what the reservations lack, by auction house.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<ShoppingGroupViewModel> Shopping { get; private set; } = [];

    /// <summary>Gets what it all costs, or why nothing shows.</summary>
    [ObservableProperty]
    public partial string ShoppingNote { get; private set; } = "";

    /// <summary>Gets the shopping list as text, to copy.</summary>
    public string ShoppingText => string.Join(Environment.NewLine, Shopping.SelectMany(group => group.Rows.Select(row => row.Name + " : " + row.Amount).Prepend(group.Name)));

    /// <summary>Gets what lies idle, the dearest first.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<StuffRowViewModel> Idle { get; private set; } = [];

    /// <summary>Gets what it is all worth, or why nothing shows.</summary>
    [ObservableProperty]
    public partial string IdleNote { get; private set; } = "";

    /// <summary>Gets whether a character is connected.</summary>
    public bool HasCharacter => Character is not null;

    /// <summary>Gets whether the professions show.</summary>
    public bool IsJobs => Tab is JobsTab.Jobs;

    /// <summary>Gets whether the crafts show.</summary>
    public bool IsCraft => Tab is JobsTab.Craft;

    /// <summary>Gets whether the shopping list shows.</summary>
    public bool IsShopping => Tab is JobsTab.Shopping;

    /// <summary>Gets whether what lies idle shows.</summary>
    public bool IsIdle => Tab is JobsTab.Idle;

    /// <summary>Gets whether a profession shows.</summary>
    public bool HasJob => Job is not null;

    /// <summary>Gets whether a craft shows.</summary>
    public bool HasRecipe => Recipe is not null;

    /// <summary>Gets whether the filters keep no recipe.</summary>
    public bool HasNoRecipe => Recipes.Count is 0;

    /// <summary>Gets whether the item was crafted before.</summary>
    public bool HasPast => Past.Count > 0;

    private CharacterState? State => Character?.Bot.State;

    private int Server => State?.ServerId ?? _prices?.Server ?? 0;

    private PriceSheet Sheet => _prices?.For(Server) ?? PriceSheet.Empty;

    /// <summary>Initializes a new instance of the <see cref="JobsViewModel"/> class.</summary>
    /// <param name="localizer">The app's texts.</param>
    /// <param name="bots">The characters.</param>
    /// <param name="profiles">The profiles, where a craft's is made.</param>
    /// <param name="preferences">What the app remembers, or <see langword="null"/> to remember nothing.</param>
    public JobsViewModel(Localizer localizer, BotsViewModel bots, ProfilesViewModel profiles, AppPreferences? preferences = null)
    {
        Localizer = localizer;
        _bots = bots;
        _profiles = profiles;
        _preferences = preferences;

        foreach (var (key, level) in preferences?.JobGoals ?? new Dictionary<string, int>())
            _goals[key] = level;

        KeptFilters.Attach(this, preferences, "Jobs", nameof(OnlyMine));
    }

    /// <summary>Reads the page again, once anything it rests on changed.</summary>
    /// <param name="services">The host's services, once it runs.</param>
    public void Refresh(IServiceProvider? services)
    {
        if (services is not null && _tables is null && services.GetService<GameTables>() is { } tables)
        {
            _tables = tables;
            _names = new ItemOrigins(Localizer, tables, services.GetService<GameTexts>(), null, null);
            _icons = GameIcons.Of(tables);
            _prices = services.GetService<PriceBook>();
            _means = services.GetService<GameMaps>() is null ? null : services.GetService<CraftMeans>();
            _crafts = services.GetService<CraftBook>();
            _guard = services.GetService<StockGuard>();
            _stocks = services.GetService<StockBook>();
            _rules = services.GetService<StockRuleBook>();
            _runs = services.GetService<RunBook>();
            _operations = services.GetService<OperationBook>();
            _crushes = services.GetService<CrushBook>();
            _runes = new RuneBook(tables);
            _time = services.GetService<TimeProvider>() ?? TimeProvider.System;
        }

        ReadCharacters();

        var shown = (Tab, Character?.Bot.Key, State?.Jobs, State?.Inventory, Sheet, Localizer.Culture, (_guard?.Version, _stocks?.Version), (_runs?.Version, _operations?.Version, _crafts?.All));

        if (_tables is null || shown.Equals(_shown))
            return;

        _shown = shown;
        Read();
    }

    private static string Key(CharacterKey character, int jobId)
    {
        return $"{character.CharacterId}:{jobId}";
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

    private void Read()
    {
        if (_tables is not { } tables)
            return;

        if (!Equals(_mastered, (Character?.Bot.Key, State?.Jobs)))
        {
            _mastered = (Character?.Bot.Key, State?.Jobs);
            _gives.Clear();
        }

        _reckoner = new CraftReckoner(tables, Sheet.Prices, State, _guard, _crafts, Gives, Rates());

        switch (Tab)
        {
            case JobsTab.Jobs:
                ReadJobs(tables);
                break;
            case JobsTab.Craft:
                ReadRecipes(tables);
                break;
            case JobsTab.Shopping:
                ReadShopping(tables);
                break;
            default:
                ReadIdle(tables, _reckoner);
                break;
        }
    }

    private bool Gives(int itemId, CraftSource source)
    {
        if (!_gives.TryGetValue((itemId, source), out var gives))
            _gives[(itemId, source)] = gives = _means is not null && (source is CraftSource.Harvest ? State is { } state && _means.MayHarvest(state, itemId) : source is CraftSource.Fight && _means.MayFight(itemId));

        return gives;
    }

    private IEnumerable<RunRecord> Own()
    {
        return Character?.Bot.Key is { } key ? (_runs?.Runs ?? []).Where(run => run.AccountId == key.AccountId && run.CharacterId == key.CharacterId) : [];
    }

    // How many of each item an hour gave, over the sessions that gave some.
    private Dictionary<int, double> Rates()
    {
        return Own().Where(run => run.StoppedAt - run.StartedAt >= _shortest)
            .SelectMany(run => run.Items.Select(item => (Id: item.Key, Count: item.Value, Hours: (run.StoppedAt - run.StartedAt).TotalHours)))
            .GroupBy(item => item.Id).ToDictionary(item => item.Key, item => item.Sum(part => part.Count) / item.Sum(part => part.Hours));
    }

    private void ReadJobs(GameTables tables)
    {
        var today = _time.GetLocalNow().Date;
        var learned = Own().Where(run => TimeZoneInfo.ConvertTime(run.StartedAt, _time.LocalTimeZone).Date == today).SelectMany(run => run.Jobs).GroupBy(job => job.JobId).ToDictionary(job => job.Key, job => job.Sum(part => part.Experience));
        var worked = tables.Jobs.Skills.ToArray().Select(skill => skill.JobId).ToHashSet();
        var jobs = (State?.Jobs.Values ?? []).Where(job => job.JobId is not D3B.Data.Jobs.Job.Base && worked.Contains(job.JobId) && job.Level > 0).OrderByDescending(job => job.Level).ThenBy(job => job.JobId).ToList();
        var chosen = jobs.Find(job => job.JobId == Job?.JobId) ?? (jobs.Count > 0 ? jobs[0] : null);

        Jobs = [.. jobs.Select(job => new JobRowViewModel(job.JobId, NameOf(job.JobId), Localizer.Format("QuestsLevel", job.Level), DetailOf(job), ShareOf(job), job == chosen, ShowJob))];
        Job = Jobs.FirstOrDefault(row => row.IsSelected);
        WaysNote = chosen is null ? Localizer[HasCharacter ? "JobsUnknown" : "JobsNobody"] : chosen.Level >= JobLearning.HighestLevel ? Localizer["JobsHighest"] : Localizer["JobsWaysHelp"];
        ReadGoal(chosen);
        Ways = chosen is null || chosen.Level >= JobLearning.HighestLevel ? [] : WaysOf(tables, chosen, Math.Max(1, chosen.NextLevelFloor - chosen.Experience));

        string DetailOf(CharacterJob job)
        {
            var left = job.Level >= JobLearning.HighestLevel ? Localizer["JobsHighest"] : Localizer.Format("JobsLeft", Number(job.NextLevelFloor - job.Experience));

            return learned.GetValueOrDefault(job.JobId) is > 0 and var gained ? left + " · " + Localizer.Format("JobsToday", Number(gained)) : left;
        }
    }

    private static double ShareOf(CharacterJob job)
    {
        return job.NextLevelFloor > job.LevelFloor ? 100.0 * (job.Experience - job.LevelFloor) / (job.NextLevelFloor - job.LevelFloor) : 100;
    }

    private void ReadGoal(CharacterJob? job)
    {
        _filling = true;
        Goal = job is null || Character is null ? null : _goals.TryGetValue(Key(Character.Bot.Key, job.JobId), out var goal) ? goal : Math.Min(JobLearning.HighestLevel, job.Level + 1);
        _filling = false;
        GoalText = job is null || Goal is not { } wanted ? "" : wanted <= job.Level ? Localizer["JobsGoalReached"] : Localizer.Format("JobsGoalLeft", Number(JobLearning.FloorOf((int)wanted) - job.Experience));
    }

    // What harvests cost is their time, what crafts cost their ingredients: the harvests come first, then the crafts from the cheapest.
    private List<JobWayViewModel> WaysOf(GameTables tables, CharacterJob job, long left)
    {
        var hourly = Own().Where(run => run.StoppedAt - run.StartedAt >= _shortest).Select(run => (Hours: (run.StoppedAt - run.StartedAt).TotalHours, Gained: run.Jobs.Where(part => part.JobId == job.JobId).Sum(part => part.Experience))).Where(run => run.Gained > 0).ToList();
        var pace = hourly.Count > 0 ? Localizer.Format("JobsTime", Span(TimeSpan.FromHours(left * hourly.Sum(run => run.Hours) / hourly.Sum(run => run.Gained)))) : Localizer["JobsNoTime"];
        var ways = tables.Jobs.Skills.ToArray()
            .Where(skill => skill.JobId == job.JobId && skill.GatheredItemId != Skill.NoItem && skill.MinLevel <= job.Level)
            .DistinctBy(skill => skill.GatheredItemId).OrderByDescending(skill => skill.MinLevel).Take(MostHarvests)
            .Select(skill => (skill.GatheredItemId, Each: JobLearning.OfHarvest(tables.Items.TryGetItem(skill.GatheredItemId, out var item) ? item.Level : skill.MinLevel)))
            .Select(harvest => new JobWayViewModel(
                Localizer.Format("JobsHarvest", Number(Times(harvest.Each)), _names!.ItemName(harvest.GatheredItemId)),
                Localizer.Format("JobsEach", harvest.Each) + " · " + pace,
                Localizer["JobsFree"],
                Localizer["JobsMeasured"],
                true,
                null))
            .ToList();

        var crafts = tables.Recipes.Lines.ToArray().Where(line => line.JobId == job.JobId).Select(line => line.ItemId).Distinct()
            .Where(id => _reckoner!.MayCraft(id))
            .Select(id => (Id: id, Gives: _reckoner!.ExperienceOf(id, job.Level), Cost: _reckoner.CraftCostOf(id)))
            .Where(craft => craft is { Gives.Each: >= 1, Cost: not null })
            .Select(craft => (craft.Id, craft.Gives, Count: Times(craft.Gives.Each), Cost: craft.Cost!.Value))
            .OrderBy(craft => craft.Count * craft.Cost).ThenBy(craft => craft.Id).Take(MostCrafts);

        ways.AddRange(crafts.Select(craft => new JobWayViewModel(
            Localizer.Format("JobsCraft", Number(craft.Count), _names!.ItemName(craft.Id)),
            Localizer.Format("JobsEach", craft.Gives.Each) + (Sheet.Prices.GetValueOrDefault(craft.Id) is > 0 and var price ? " · " + Localizer.Format("JobsResale", Kamas(Net(price * craft.Count))) : ""),
            Kamas(craft.Count * craft.Cost),
            Localizer[craft.Gives.IsSeen ? "JobsSeen" : "JobsReckoned"],
            craft.Gives.IsSeen,
            new RelayCommand(() => ShowCraft(craft.Id, (int)Math.Min(craft.Count, CraftingModule.MostCrafted))))));

        return ways;

        long Times(double each)
        {
            return (long)Math.Ceiling(left / each);
        }
    }

    private void ReadRecipes(GameTables tables)
    {
        var crafted = tables.Recipes.Lines.ToArray().DistinctBy(line => line.ItemId).ToList();
        var crafter = Crafter?.Id ?? PriceChoiceViewModel.Everything;

        _filling = true;
        Crafters = [new PriceChoiceViewModel(PriceChoiceViewModel.Everything, Localizer["JobsEveryCrafter"]), .. crafted.Select(line => line.JobId).Distinct().Select(id => new PriceChoiceViewModel(id, id is D3B.Data.Jobs.Job.Base ? Localizer["JobsNoJob"] : NameOf(id))).OrderBy(choice => choice.Name, StringComparer.CurrentCulture)];
        Crafter = Crafters.FirstOrDefault(choice => choice.Id == crafter) ?? Crafters[0];
        _filling = false;

        var query = Query.Trim();

        Recipes =
        [
            .. crafted.Where(line => crafter is PriceChoiceViewModel.Everything || line.JobId == crafter)
                .Where(line => !OnlyMine || State is null || _reckoner!.MayCraft(line.ItemId))
                .Select(line => (line.ItemId, line.JobId, Name: _names!.ItemName(line.ItemId)))
                .Where(row => query.Length is 0 || Localizer.Culture.CompareInfo.IndexOf(row.Name, query, System.Globalization.CompareOptions.IgnoreCase | System.Globalization.CompareOptions.IgnoreNonSpace) >= 0)
                .Select(row => (row.ItemId, row.JobId, row.Name, Gain: _reckoner!.CraftCostOf(row.ItemId) is { } cost && Sheet.Prices.GetValueOrDefault(row.ItemId) is > 0 and var price ? Net(price) - cost : (long?)null))
                .OrderByDescending(row => row.Gain ?? long.MinValue).ThenBy(row => row.Name, StringComparer.CurrentCulture)
                .Take(MostRecipes)
                .Select(row => new RecipeRowViewModel(
                    row.ItemId,
                    _icons?.Item(row.ItemId),
                    row.Name,
                    Localizer.Format("JobsRecipeDetail", Crafters.First(choice => choice.Id == row.JobId).Name, tables.Items.TryGetItem(row.ItemId, out var item) ? item.Level : 0),
                    row.Gain is { } gain ? Signed(gain) : Localizer["JobsUnpriced"],
                    row.Gain > 0,
                    SelectRecipe)),
        ];

        Show(Recipes.FirstOrDefault(row => row.ItemId == Recipe?.ItemId) ?? Recipe ?? (Recipes.Count > 0 ? Recipes[0] : null));
    }

    private void Show(RecipeRowViewModel? recipe)
    {
        foreach (var row in Recipes)
            row.IsSelected = row == recipe;

        if (recipe?.ItemId != Recipe?.ItemId)
            Done = "";

        Recipe = recipe;
        Reckon();
    }

    private void Reckon()
    {
        if (Recipe is not { } recipe || _reckoner is null || _tables is null)
        {
            (Strategies, Tree, Outcomes, Past, Barred, _reckoned) = ([], [], [], [], "", null);

            return;
        }

        var count = (int)Math.Clamp(Amount ?? 1, 1, CraftingModule.MostCrafted);
        var ways = new[] { CraftPace.Cheapest, CraftPace.Balanced, CraftPace.Fastest }.Select(pace => (Pace: pace, Reckoned: _reckoner.Reckon(recipe.ItemId, count, pace))).ToList();

        _reckoned = ways.Find(way => way.Pace == Pace).Reckoned;
        Strategies = [.. ways.Where(way => way.Reckoned is not null).Select(way => StrategyOf(way.Pace, way.Reckoned!))];
        Tree = _reckoned is null ? [] : [.. _reckoned.Plan.Root.Parts.SelectMany(part => LinesOf(part, 0))];
        Outcomes = _reckoned is null ? [] : OutcomesOf(recipe.ItemId, count, _reckoned);
        Past = PastOf(recipe.ItemId);
        Barred = State is not null && !_reckoner.MayCraft(recipe.ItemId) && _tables.Recipes.LinesOf(recipe.ItemId) is [var line, ..] && _tables.Items.TryGetItem(recipe.ItemId, out var item)
            ? Localizer.Format("JobsBarred", NameOf(line.JobId), item.Level, State.Jobs.GetValueOrDefault(line.JobId)?.Level ?? 0)
            : "";
    }

    private StrategyViewModel StrategyOf(CraftPace pace, CraftReckoning reckoned)
    {
        var gathered = reckoned.Plan.Needs.Where(need => need.Source is not CraftSource.Buy).ToList();
        var gathers = gathered.Count is 0
            ? Localizer["JobsNothingToGather"]
            : string.Join(", ", gathered.Select(need => Localizer.Format($"JobsGets{need.Source}", Number(need.Amount), _names!.ItemName(need.ItemId)))) + " · " + (reckoned.Time is { } time ? Localizer.Format("JobsTime", Span(time)) : Localizer["JobsNoTime"]);

        return new StrategyViewModel(
            pace,
            Localizer[$"JobsPace{pace}"],
            reckoned.Unpriced.Count is 0 ? Kamas(reckoned.ToPay) : Localizer["JobsNotKnown"],
            reckoned.Unpriced.Count is 0 ? Localizer.Format("JobsRealCost", Kamas(reckoned.Cost)) : Localizer.Format("JobsNoPriceOf", string.Join(", ", reckoned.Unpriced.Select(_names!.ItemName))),
            gathers,
            pace == Pace,
            ShowPace);
    }

    private IEnumerable<IngredientViewModel> LinesOf(CraftNode node, int depth)
    {
        var lacking = node.Amount - node.Held;
        var price = Sheet.Prices.GetValueOrDefault(node.ItemId);

        return
        [
            new IngredientViewModel(
                depth,
                _names!.ItemName(node.ItemId),
                Number(node.Amount),
                Number(node.Held),
                Number(lacking),
                Localizer[node.Source is { } source ? $"JobsWay{source}" : "JobsWayHeld"],
                node.Source is not CraftSource.Buy ? "" : price > 0 ? Kamas(price * lacking) : Localizer["JobsUnpriced"],
                lacking > 0),
            .. node.Parts.SelectMany(part => LinesOf(part, depth + 1)),
        ];
    }

    // What the purse holds more or less in the end: what is held could have been sold as it is (D788).
    private List<OutcomeViewModel> OutcomesOf(int itemId, int count, CraftReckoning reckoned)
    {
        var isKnown = reckoned.Unpriced.Count is 0;
        var price = Sheet.Prices.GetValueOrDefault(itemId);
        long? sold = Net(reckoned.Kept);
        long? crafted = isKnown && price > 0 ? Net(price * count) - reckoned.ToPay : null;
        var estimate = _runes?.CrushOf(itemId, Sheet.Prices);
        var percent = PercentOf(itemId);
        long? crushed = isKnown && estimate is not null && percent is { } known ? Net((long)(estimate.Worth * count * known / 100)) - reckoned.ToPay : null;
        var best = new[] { sold, crafted, crushed }.Max();
        var level = _tables!.Recipes.LinesOf(itemId) is [var line, ..] ? State?.Jobs.GetValueOrDefault(line.JobId)?.Level : null;
        var learned = level is { } reached ? _reckoner!.ExperienceOf(itemId, reached) : default;
        var experience = learned.Each * count;

        return
        [
            new OutcomeViewModel(Localizer["JobsSell"], Result(sold), Localizer["JobsSellDetail"], sold == best),
            new OutcomeViewModel(Localizer["JobsMake"], Result(crafted), crafted is null ? Localizer["JobsPriceLacks"] : Localizer.Format("JobsMakeDetail", Kamas(Net(price * count)), Kamas(reckoned.ToPay)), crafted == best),
            new OutcomeViewModel(Localizer["JobsCrush"], Result(crushed), estimate is null ? Localizer["JobsNoCrush"] : percent is null ? Localizer["JobsNoPercent"] : Localizer.Format("JobsCrushDetail", Math.Round(percent.Value).ToString("N0", Localizer.Culture)), crushed == best),
            new OutcomeViewModel(
                Localizer["JobsProgress"],
                experience > 0 ? Localizer.Format("JobsGained", Number((long)experience)) : Localizer[level is null ? "JobsNotKnown" : "JobsNoExperience"],
                experience <= 0 ? "" : Localizer[learned.IsSeen ? "JobsSeen" : "JobsReckoned"] + (crafted is not { } left ? "" : " · " + (left >= sold ? Localizer["JobsPaysForItself"] : Localizer.Format("JobsPerPoint", ((sold!.Value - left) / experience).ToString("0.##", Localizer.Culture)))),
                false),
        ];

        string Result(long? kamas)
        {
            return kamas is { } known ? Signed(known) : Localizer["JobsNotKnown"];
        }
    }

    // The last coefficient known on this server, whoever saw it.
    private double? PercentOf(int itemId)
    {
        var own = (_crushes?.All ?? []).LastOrDefault(crush => crush.ServerId == Server && crush.ItemId == itemId && crush.Percent is not null);

        return _prices?.Shared.CrushOf(Server, itemId) is { } shared && (own is null || shared.At > own.At) ? shared.Percent : own?.Percent;
    }

    private List<StuffRowViewModel> PastOf(int itemId)
    {
        if (_prices is null)
            return [];

        var paid = new PaidPrices(_operations, _prices);

        return
        [
            .. (_crafts?.All ?? []).Where(craft => craft.ItemId == itemId && craft.ServerId == Server).Reverse().Take(MostPast).Select(craft =>
            {
                var lines = _tables!.Recipes.LinesOf(itemId).ToArray();
                var real = lines.Select(line => (line.Quantity, Cost: paid.Of(craft.ServerId, line.IngredientId, craft.At))).ToList();
                var foreseen = lines.Select(line => paid.Average(craft.ServerId, line.IngredientId, craft.At) * line.Quantity * craft.Count).ToList();
                var isKnown = real.TrueForAll(part => part.Cost is not null);

                return new StuffRowViewModel(
                    Localizer.Format("JobsPastName", Number(craft.Count), TimeZoneInfo.ConvertTime(craft.At, _time.LocalTimeZone).ToString("g", Localizer.Culture)),
                    (foreseen.Contains(null) ? Localizer["JobsPastUnforeseen"] : Localizer.Format("JobsPastForeseen", Kamas(foreseen.Sum() ?? 0))) + (real.Exists(part => part.Cost is { IsPaid: false }) ? " · " + Localizer["JobsPastAverage"] : "") + (craft.Experience > 0 ? " · " + Localizer.Format("JobsGained", Number(craft.Experience)) : ""),
                    isKnown ? Kamas((long)Math.Round(real.Sum(part => part.Cost!.Value.Price * part.Quantity) * craft.Count)) : Localizer["JobsNotKnown"]);
            }),
        ];
    }

    private void ReadShopping(GameTables tables)
    {
        var wanted = State is not { } state || _guard is null ? [] : _guard.Rules.Where(rule => rule.Kind is StockRuleKind.Reserve && rule.ItemId > 0 && (rule.ServerId is 0 || rule.ServerId == state.ServerId))
            .GroupBy(rule => rule.ItemId).Select(rules => (Id: rules.Key, Wanted: rules.Sum(rule => rule.Quantity), Held: _guard.Owned(state, rules.Key))).Where(item => item.Wanted > item.Held).ToList();

        Shopping =
        [
            .. wanted.GroupBy(item => tables.Items.TryGetItem(item.Id, out var data) && tables.Items.TryGetType(data.TypeId, out var type) ? AuctionHouses.HouseOf(type) : null).OrderBy(house => house.Key is null).ThenBy(house => house.Key)
                .Select(house => new ShoppingGroupViewModel(
                    Localizer[house.Key is { } kind ? $"JobsHouse{kind}" : "JobsNoHouse"],
                    Kamas(house.Sum(CostOf)),
                    [
                        .. house.OrderByDescending(CostOf).Select(item => new StuffRowViewModel(
                            $"{Number(item.Wanted - item.Held)} × {_names!.ItemName(item.Id)}",
                            Localizer.Format("JobsReserved", Number(item.Wanted), Number(item.Held)),
                            CostOf(item) is > 0 and var cost ? Kamas(cost) : Localizer["JobsUnpriced"])),
                    ])),
        ];

        var unpriced = wanted.Count(item => CostOf(item) <= 0);

        ShoppingNote = State is null ? Localizer["JobsNobody"]
            : wanted.Count is 0 ? Localizer["JobsNothingToBuy"]
            : Localizer.Format("JobsToBuy", Kamas(wanted.Sum(CostOf))) + (unpriced > 0 ? " · " + Localizer.Plural("JobsUnpricedCount", unpriced) : "");

        long CostOf((int Id, long Wanted, long Held) item)
        {
            return Sheet.Prices.GetValueOrDefault(item.Id) * (item.Wanted - item.Held);
        }
    }

    private void ReadIdle(GameTables tables, CraftReckoner reckoner)
    {
        if (State is not { } state || _guard is null || _stocks is null)
        {
            (Idle, IdleNote) = ([], Localizer["JobsNobody"]);

            return;
        }

        var prices = Sheet.Prices;
        var spare = _stocks.Stocks.Values.Where(stock => stock.Key.ServerId == state.ServerId && stock.Key.Place is StockPlace.Bags or StockPlace.Bank or StockPlace.HavenBag).SelectMany(stock => stock.Items.Keys)
            .Concat(state.Inventory.Values.Where(stack => !stack.IsWorn).Select(stack => stack.ItemId)).Distinct()
            .Select(id => (Id: id, Count: Math.Min(_guard.Owned(state, id), _guard.Spare(state, id, StockUse.Other, null)))).Where(item => item.Count > 0).ToDictionary(item => item.Id, item => item.Count);

        // What the whole recipe is held for, and brings more than its ingredients sold as they are.
        var crafts = tables.Recipes.Lines.ToArray().GroupBy(line => line.ItemId)
            .Where(recipe => recipe.All(line => spare.GetValueOrDefault(line.IngredientId) >= line.Quantity) && reckoner.MayCraft(recipe.Key) && prices.GetValueOrDefault(recipe.Key) > 0)
            .Select(recipe => (ItemId: recipe.Key, Count: recipe.Min(line => spare[line.IngredientId] / line.Quantity), Gain: Net(prices[recipe.Key]) - Net(recipe.Sum(line => prices.GetValueOrDefault(line.IngredientId) * line.Quantity)), Lines: recipe.ToList()))
            .Where(craft => craft.Gain > 0).ToList();
        var ideas = spare.Select(item =>
        {
            var sold = Net(prices.GetValueOrDefault(item.Key) * item.Value);
            var craft = crafts.Where(craft => craft.Lines.Exists(line => line.IngredientId == item.Key)).OrderByDescending(craft => craft.Gain * craft.Count).FirstOrDefault();
            var crushed = PercentOf(item.Key) is { } percent && _runes?.CrushOf(item.Key, prices) is { } estimate ? Net((long)(estimate.Worth * item.Value * percent / 100)) : 0;
            var (idea, reason) = craft.ItemId > 0 ? ("JobsIdeaCraft", Localizer.Format("JobsIdeaCraftWhy", Number(craft.Count), _names!.ItemName(craft.ItemId), Kamas(craft.Gain * craft.Count)))
                : crushed > sold ? ("JobsIdeaCrush", Localizer.Format("JobsIdeaCrushWhy", Kamas(crushed)))
                : sold > 0 ? ("JobsIdeaSell", Localizer["JobsIdeaSellWhy"])
                : ("JobsIdeaNone", Localizer["JobsIdeaNoneWhy"]);

            return (Worth: Math.Max(sold, crushed), Row: new StuffRowViewModel($"{Number(item.Value)} × {_names!.ItemName(item.Key)}", reason, Math.Max(sold, crushed) is > 0 and var worth ? Kamas(worth) : Localizer["JobsUnpriced"], Localizer[idea]));
        }).OrderByDescending(item => item.Worth).ToList();

        Idle = [.. ideas.Take(MostIdle).Select(item => item.Row)];
        IdleNote = ideas.Count is 0 ? Localizer["JobsNothingIdle"] : Localizer.Plural("JobsIdleCount", ideas.Count) + " · " + Kamas(ideas.Sum(item => item.Worth)) + (ideas.Count > MostIdle ? " · " + Localizer.Format("JobsIdleFirst", MostIdle) : "");
    }

    // What a sale leaves once the house took its tax.
    private static long Net(long worth)
    {
        return (long)(worth * (1 - AuctionHouses.Tax));
    }

    private string NameOf(int jobId)
    {
        return _tables!.Jobs.TryGetJob(jobId, out var job) ? _names!.Name(job.NameId, jobId) : $"#{jobId}";
    }

    private string Number(long value)
    {
        return value.ToString("N0", Localizer.Culture);
    }

    private string Kamas(long value)
    {
        return Localizer.Format("PricesKamas", Number(value));
    }

    private string Signed(long value)
    {
        return Localizer.Format("PricesKamas", value.ToString("+#,0;-#,0;0", Localizer.Culture));
    }

    private string Span(TimeSpan time)
    {
        return time.TotalHours >= 1 ? Localizer.Format("JobsHours", (int)time.TotalHours, time.Minutes) : Localizer.Format("JobsMinutes", Math.Max(1, (int)Math.Ceiling(time.TotalMinutes)));
    }

    private void ShowCharacter(BotViewModel bot)
    {
        _chosen = bot.Bot.Key;
        Characters.Clear();
        Refresh(null);
    }

    private void ShowJob(int jobId)
    {
        Job = Jobs.First(job => job.JobId == jobId);
        Read();
    }

    private void SelectRecipe(int itemId)
    {
        Show(Recipes.FirstOrDefault(row => row.ItemId == itemId));
    }

    // From a way to a level: the recipe may be one the filters would hide.
    private void ShowCraft(int itemId, int count)
    {
        _filling = true;
        (Query, Crafter, Amount) = (_names!.ItemName(itemId), null, count);
        _filling = false;
        Tab = JobsTab.Craft;
        Refresh(null);
        SelectRecipe(itemId);
    }

    private void ShowPace(CraftPace pace)
    {
        Pace = pace;
        Reckon();
    }

    partial void OnQueryChanged(string value)
    {
        Filter();
    }

    partial void OnOnlyMineChanged(bool value)
    {
        Filter();
    }

    partial void OnCrafterChanged(PriceChoiceViewModel? value)
    {
        Filter();
    }

    partial void OnAmountChanged(decimal? value)
    {
        Done = "";

        if (!_filling)
            Reckon();
    }

    partial void OnGoalChanged(decimal? value)
    {
        if (_filling || value is not { } level || Job is not { } job || Character is not { } character || State?.Jobs.GetValueOrDefault(job.JobId) is not { } known)
            return;

        _goals[Key(character.Bot.Key, job.JobId)] = (int)level;
        _preferences?.RememberJobGoals(_goals);
        ReadGoal(known);
    }

    private void Filter()
    {
        if (!_filling && IsCraft)
            Read();
    }

    [RelayCommand]
    private void ShowTab(JobsTab tab)
    {
        Tab = tab;
        Refresh(null);
    }

    [RelayCommand]
    private void ShowRecipes()
    {
        _filling = true;
        (Query, Crafter) = ("", Job is { } job ? new PriceChoiceViewModel(job.JobId, job.Name) : null);
        _filling = false;
        Recipe = null;
        Tab = JobsTab.Craft;
        Refresh(null);
    }

    [RelayCommand]
    private void MakeProfile()
    {
        if (Recipe is not { } recipe || _reckoned is null || _profiles.Activities.FirstOrDefault(choice => choice.Definition?.Id == CraftingModule.ActivityId) is not { Definition: { } definition } activity)
            return;

        var name = recipe.Name;

        for (var number = 2; _profiles.IsTaken(name, null); number++)
            name = $"{recipe.Name} {number}";

        _profiles.Create(name, activity, definition.Settings.Write(new CraftSettings
        {
            Items = [new ItemAmount(recipe.ItemId, _reckoned.Plan.Root.Amount)],
            Pace = Pace,
            Fight = _reckoned.Plan.Needs.Any(need => need.Source is CraftSource.Fight),
        }));
        Done = Localizer.Format("JobsProfileMade", name);
    }

    /// <summary>Reserves what the craft shown takes, held or not: what lacks goes to the shopping list (D790).</summary>
    [RelayCommand]
    private async Task ReserveAsync()
    {
        if (_reckoned is not { } reckoned || _rules is null || State is not { } state)
            return;

        var needed = reckoned.Plan.Taken.Select(taken => (Id: taken.Key, Count: (long)taken.Value)).Concat(reckoned.Plan.Needs.Select(need => (Id: need.ItemId, Count: (long)need.Amount))).GroupBy(part => part.Id);
        var kept = true;

        foreach (var item in needed)
            kept &= await _rules.AddAsync(new StockRule(StockRuleKind.Reserve, item.Key, 0, state.ServerId, 0, item.Sum(part => part.Count), StockUse.Craft, null, _time.GetUtcNow()));

        Done = Localizer[kept ? "JobsReservedDone" : "JobsReservedFailed"];
    }
}
