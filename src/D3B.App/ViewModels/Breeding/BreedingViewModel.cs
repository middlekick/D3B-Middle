using System.Collections.Frozen;
using System.Collections.ObjectModel;
using System.Globalization;
using Avalonia;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.App.Hosting;
using D3B.App.Localization;
using D3B.App.ViewModels.Quests;
using D3B.App.ViewModels.Smithmagic;
using D3B.Bot.Auctions;
using D3B.Bot.Banks;
using D3B.Bot.Breeding;
using D3B.Bot.Characters;
using D3B.Bot.Crafting;
using D3B.Bot.Fighting;
using D3B.Bot.Fights;
using D3B.Bot.Prices;
using D3B.Bot.Settings;
using D3B.Data;
using D3B.Data.Mounts;
using D3B.Data.Texts;
using D3B.Data.World;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.App.ViewModels.Breeding;

/// <summary>The breeding's tab (D724): the mount wanted, its parents generation by generation, the mounts owned, what to do next and when, and the runs that catch, craft and buy.</summary>
/// <remarks>D3B acts on no paddock: none of its requests was measured. What there is to do there is said, for the player to do.</remarks>
internal sealed partial class BreedingViewModel : ObservableObject
{
    private const int MostTasks = 12;
    private const double Indentation = 14;

    private readonly BotsViewModel _bots;
    private readonly ProfilesViewModel _profiles;
    private readonly AppPreferences? _preferences;
    private IServiceProvider? _services;
    private GameTables? _tables;
    private GameWorld? _world;
    private BreedingPlanner? _planner;
    private BreedingBook? _book;
    private PriceBook? _prices;
    private BankLedger? _banks;
    private GameIcons? _icons;
    private SmithmagicNames? _names;
    private CultureInfo? _culture;
    private CharacterKey? _chosen;
    private IReadOnlyList<BreedingRowViewModel> _all = [];
    private BreedingPlan? _plan;
    private (object?, object?, object?, object?, object?) _said;
    private bool _reading;

    /// <summary>Gets the app's texts.</summary>
    public Localizer Localizer { get; }

    /// <summary>Gets the characters in game.</summary>
    public ObservableCollection<QuestCharacterViewModel> Characters { get; } = [];

    /// <summary>Gets the character whose mounts show, or <see langword="null"/> when none is in game.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCharacter))]
    public partial BotViewModel? Character { get; private set; }

    /// <summary>Gets the species' names, every one first.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<string> Species { get; private set; } = [];

    /// <summary>Gets or sets the species shown, 0 for all of them.</summary>
    [ObservableProperty]
    public partial int SpeciesIndex { get; set; }

    /// <summary>Gets or sets what the names shown contain.</summary>
    [ObservableProperty]
    public partial string Query { get; set; } = "";

    /// <summary>Gets the mounts shown, by species then generation.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<BreedingRowViewModel> Rows { get; private set; } = [];

    /// <summary>Gets the mount wanted.</summary>
    [ObservableProperty]
    public partial BreedingRowViewModel? Selected { get; private set; }

    /// <summary>Gets or sets how many of it are wanted, those owned counted.</summary>
    [ObservableProperty]
    public partial decimal? Count { get; set; } = 1;

    /// <summary>Gets or sets how often two parents give the mount wanted, in percent.</summary>
    [ObservableProperty]
    public partial decimal? Chance { get; set; } = new BreedingOptions().Chance;

    /// <summary>Gets or sets how many paddocks are used.</summary>
    [ObservableProperty]
    public partial decimal? Paddocks { get; set; } = new BreedingOptions().Paddocks;

    /// <summary>Gets how full the paddocks' gauges may be kept.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<string> Tiers { get; private set; } = [];

    /// <summary>Gets or sets how full they are.</summary>
    [ObservableProperty]
    public partial int TierIndex { get; set; }

    /// <summary>Gets or sets whether two mounts that bred are made into one that breeds again.</summary>
    [ObservableProperty]
    public partial bool Clones { get; set; } = true;

    /// <summary>Gets or sets whether the plan counts on buying the mounts cheaper to buy.</summary>
    [ObservableProperty]
    public partial bool Buys { get; set; }

    /// <summary>Gets the mounts on the way to the one wanted, it first.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<BreedingStepViewModel> Steps { get; private set; } = [];

    /// <summary>Gets what to do, what can be done now first.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<BreedingTaskViewModel> Tasks { get; private set; } = [];

    /// <summary>Gets what it takes: the time, the matings and the cost.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<string> Summary { get; private set; } = [];

    /// <summary>Gets the time and the cost, in a line, nothing when there is nothing to breed.</summary>
    [ObservableProperty]
    public partial string Headline { get; private set; } = "";

    /// <summary>Gets what the account owns and how old the reading is.</summary>
    [ObservableProperty]
    public partial string OwnedText { get; private set; } = "";

    /// <summary>Gets whether the game's data are read.</summary>
    [ObservableProperty]
    public partial bool IsAvailable { get; private set; }

    /// <summary>Gets whether wild mounts are lacking.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CaptureCommand))]
    public partial bool NeedsCaptures { get; private set; }

    /// <summary>Gets whether nets or fuels are lacking.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CraftCommand), nameof(BuyCommand))]
    public partial bool NeedsItems { get; private set; }

    /// <summary>Gets whether a character is in game.</summary>
    public bool HasCharacter => Character is not null;

    /// <summary>Initializes a new instance of the <see cref="BreedingViewModel"/> class.</summary>
    /// <param name="localizer">The app's texts.</param>
    /// <param name="bots">The characters.</param>
    /// <param name="profiles">The profiles, which the captures, the crafts and the purchases become.</param>
    /// <param name="preferences">What the app remembers: the mount wanted lasts for days.</param>
    public BreedingViewModel(Localizer localizer, BotsViewModel bots, ProfilesViewModel profiles, AppPreferences? preferences = null)
    {
        Localizer = localizer;
        _bots = bots;
        _profiles = profiles;
        _preferences = preferences;
    }

    private static int Whole(decimal? value, int least)
    {
        return (int)Math.Clamp(value ?? least, least, 1_000);
    }

    /// <summary>Reads the mounts of the character shown, in the language chosen.</summary>
    /// <param name="services">The host's services, once it runs.</param>
    public void Refresh(IServiceProvider? services)
    {
        if (services is not null && _services is null)
        {
            _services = services;
            _tables = services.GetService<GameTables>();
            _world = services.GetService<GameWorld>();
            _book = services.GetService<BreedingBook>();
            _prices = services.GetService<PriceBook>();
            _banks = services.GetService<BankLedger>();
            _icons = GameIcons.Of(_tables);

            if (_tables is not null)
            {
                _names = new SmithmagicNames(Localizer, _tables, services.GetService<GameTexts>());
                _planner = new BreedingPlanner(_tables);
                IsAvailable = true;
            }
        }

        if (!IsAvailable)
            return;

        var relabelled = !Localizer.Culture.Equals(_culture);

        if (relabelled)
        {
            var isFirst = _culture is null;

            _culture = Localizer.Culture;
            Read(isFirst ? _preferences?.Breeding : null);
        }

        ReadCharacters();

        // An hour that comes changes what to do now.
        var said = ((object?)Character, (object?)OwnedStable(), (object?)PricesHere(), (object?)Character?.Bot.State.Inventory, (object?)(DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 60));

        if (!relabelled && Equals(said, _said))
            return;

        _said = said;
        Work();
    }

    // Those of the character's own server (D736).
    private FrozenDictionary<int, long> PricesHere()
    {
        return (_prices?.For(Character?.Bot.State.ServerId) ?? PriceSheet.Empty).Prices;
    }

    private Stable? OwnedStable()
    {
        return Character is { } character ? _book?.Of(character.Bot.Key.AccountId) : null;
    }

    private string TypeName(Mount mount)
    {
        return _tables!.Items.TryGetItem(mount.ItemId, out var item) && _tables.Items.TryGetType(item.TypeId, out var type) ? _names!.Text(type.NameId, type.Id) : mount.Species.ToString();
    }

    private void Read(BreedingChoice? kept)
    {
        _reading = true;

        var species = SpeciesIndex;
        var tier = TierIndex;
        var selected = Selected?.Mount.ItemId ?? kept?.ItemId;
        var mounts = _tables!.Mounts.Mounts.ToArray();

        _all =
        [
            .. mounts.OrderBy(mount => mount.Species).ThenBy(mount => mount.Generation)
                .Select(mount => new BreedingRowViewModel(mount, _names!.Item(mount.ItemId), Show) { Icon = _icons?.Item(mount.ItemId), GenerationText = Localizer.Format("BreedingGeneration", mount.Generation) })
        ];
        Species = [Localizer["BreedingEverySpecies"], .. mounts.OrderBy(mount => mount.Species).DistinctBy(mount => mount.Species).Select(TypeName)];
        Tiers = [.. _tables.Mounts.Tiers.ToArray().Select((part, i) => Localizer.Format("BreedingTier", i + 1, part.Cap.ToString("N0", _culture), part.Points))];
        SpeciesIndex = species;
        TierIndex = Math.Clamp(kept?.Options.Tier ?? tier, 0, Tiers.Count - 1);

        if (kept is not null)
        {
            (Count, Chance, Paddocks) = (kept.Count, kept.Options.Chance, kept.Options.Paddocks);
            (Clones, Buys) = (kept.Options.Clones, kept.Options.Buys);
        }

        Selected = _all.FirstOrDefault(row => row.Mount.ItemId == selected) ?? _all.FirstOrDefault(row => !row.Mount.IsWild);
        _reading = false;
        Show();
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

    private void ShowCharacter(BotViewModel bot)
    {
        _chosen = bot.Bot.Key;
        Characters.Clear();
        Refresh(null);
    }

    private void Show()
    {
        var query = Query.Trim();

        Rows = [.. _all.Where(row => (SpeciesIndex <= 0 || (int)row.Mount.Species == SpeciesIndex) && (query.Length is 0 || Localizer.Culture.CompareInfo.IndexOf(row.Name, query, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0))];

        foreach (var row in _all)
            row.IsSelected = row == Selected;
    }

    private void Show(BreedingRowViewModel chosen)
    {
        Selected = chosen;

        foreach (var row in _all)
            row.IsSelected = row == chosen;

        Change();
    }

    private BreedingOptions Options()
    {
        return new BreedingOptions { Chance = Whole(Chance, BreedingOptions.LeastChance), Paddocks = Whole(Paddocks, 1), Tier = Math.Max(0, TierIndex), Clones = Clones, Buys = Buys };
    }

    // What the player chose.
    private void Change()
    {
        if (_reading || !IsAvailable || Selected is not { } row)
            return;

        _preferences?.RememberBreeding(new BreedingChoice(row.Mount.ItemId, Whole(Count, 1), Options()));
        Work();
    }

    private void Work()
    {
        if (Selected is not { } row)
            return;

        var options = Options();
        var stable = OwnedStable();
        var owned = stable?.Mounts.Values.ToArray() ?? [];
        var plan = _plan = _planner!.Plan(row.Mount, Whole(Count, 1), owned, PricesHere(), options);
        var counts = owned.CountBy(mount => mount.ItemId).ToDictionary();

        foreach (var one in _all)
            one.Owned = counts.GetValueOrDefault(one.Mount.ItemId) is > 0 and var count ? $"×{count}" : "";

        Steps = [.. plan.Steps.Reverse().Select(step => StepOf(step, row.Mount.Generation))];
        Tasks = [.. BreedingAdvisor.Tasks(plan, stable, _tables!.Mounts, options).Take(MostTasks).Select(TaskOf)];
        Summary = [.. Summarize(plan, row.Mount, options)];
        Headline = plan.IsDone ? "" : (plan.Matings > 0 ? TimeOf(plan) + " · " : "") + Localizer.Format("BreedingSummaryTotal", Kamas(plan.Cost));
        OwnedText = OwnedOf(stable, owned);
        NeedsCaptures = plan.Captures > 0;
        NeedsItems = Items(plan).Count > 0;
    }

    private BreedingStepViewModel StepOf(BreedingStep step, int highest)
    {
        var how = step.Lacking is 0 ? ""
            : step.Pair is { } pair ? Localizer.Format("BreedingBorn", _names!.Item(pair.First), _names.Item(pair.Second)) + " · " + Localizer.Plural("BreedingMatings", (int)Math.Min(int.MaxValue, step.Matings))
            : Localizer[step.Source is BreedingSource.Capture ? "BreedingByCapture" : "BreedingByPurchase"];

        return new BreedingStepViewModel(_names!.Item(step.Mount.ItemId), Localizer.Format("BreedingGeneration", step.Mount.Generation), how, step.Lacking is 0 ? Localizer["BreedingEnough"] : Localizer.Format("BreedingLacking", step.Lacking.ToString("N0", _culture)))
        {
            Icon = _icons?.Item(step.Mount.ItemId),
            Owned = step.Owned > 0 ? Localizer.Format("BreedingOwnedOf", step.Owned) : "",
            Indent = new Thickness(Indentation * (highest - step.Mount.Generation), 3, 0, 3),
            IsDone = step.Lacking is 0,
        };
    }

    private BreedingTaskViewModel TaskOf(BreedingTask task)
    {
        var item = task.ItemId > 0 ? _names!.Item(task.ItemId) : "";
        var gauges = string.Join(Localizer["BreedingAnd"], (task.Gauges ?? []).Select(gauge => Localizer["BreedingGauge" + gauge]));
        var (text, detail) = task.Kind switch
        {
            BreedingTaskKind.Read when task.Paddock is 0 => (Localizer["BreedingTaskRead"], Localizer["BreedingTaskReadDetail"]),
            BreedingTaskKind.Read => (Localizer.Format("BreedingTaskReadPaddock", task.Paddock), Localizer["BreedingTaskReadDetail"]),
            BreedingTaskKind.Mate => (Localizer.Format("BreedingTaskMate", item), $"{Named(task.Mounts[0])} · {Named(task.Mounts[1])}"),
            BreedingTaskKind.Clone => (Localizer.Format("BreedingTaskClone", item), Localizer["BreedingTaskCloneDetail"]),
            BreedingTaskKind.Unpack => (Localizer.Plural("BreedingTaskUnpack", task.Mounts.Count), Listed(task.Mounts)),
            BreedingTaskKind.Place => (Localizer.Plural("BreedingTaskPlace", task.Mounts.Count), $"{Localizer.Format("BreedingTaskPlaceDetail", gauges)} {Listed(task.Mounts)}"),
            BreedingTaskKind.Set => (Localizer.Format("BreedingTaskSet", task.Paddock, gauges), Localizer.Plural("BreedingTaskSetDetail", task.Mounts.Count)),
            BreedingTaskKind.Wait => (Localizer.Format("BreedingTaskWait", task.Paddock, gauges), Localizer.Plural("BreedingTaskSetDetail", task.Mounts.Count)),
            BreedingTaskKind.Capture => (Localizer.Format("BreedingTaskCapture", item, task.Count.ToString("N0", _culture)), Localizer["BreedingTaskCaptureDetail"]),
            _ => (Localizer.Format("BreedingTaskPurchase", item, task.Count.ToString("N0", _culture)), Localizer["BreedingTaskPurchaseDetail"]),
        };
        var isNow = task.At is not { } at || at <= DateTimeOffset.UtcNow;

        return new BreedingTaskViewModel(text, detail, isNow ? Localizer["BreedingNow"] : task.At!.Value.ToLocalTime().ToString("g", _culture), isNow);
    }

    private string Named(OwnedMount mount)
    {
        var place = mount.Paddock is Stable.Place ? Localizer["BreedingInStable"] : Localizer.Format("BreedingInPaddock", mount.Paddock);

        return $"{_names!.Item(mount.ItemId)} ({Localizer[mount.IsMale ? "BreedingMale" : "BreedingFemale"]}, {Localizer.Format("QuestsLevel", mount.Level)}, {place})";
    }

    private string Listed(IEnumerable<OwnedMount> mounts)
    {
        return string.Join(" · ", mounts.CountBy(mount => mount.ItemId).Select(count => $"{count.Value} {_names!.Item(count.Key)}"));
    }

    private IEnumerable<string> Summarize(BreedingPlan plan, Mount mount, BreedingOptions options)
    {
        if (plan.IsDone)
        {
            yield return Localizer["BreedingOwnedAlready"];
            yield break;
        }

        if (plan.Matings > 0)
        {
            yield return TimeOf(plan);
            yield return Localizer.Format("BreedingSummaryWork", plan.Matings.ToString("N0", _culture), plan.Loads.ToString("N0", _culture));
        }

        if (plan.Captures > 0)
            yield return Localizer.Format("BreedingSummaryCaptures", plan.Captures.ToString("N0", _culture));

        yield return Localizer.Format("BreedingSummaryCost", Kamas(plan.Cost), Kamas(plan.FuelCost), Kamas(plan.NetCost), Kamas(plan.MountCost)) + (plan.Unpriced > 0 ? " · " + Localizer.Plural("DofusSummaryUnpriced", plan.Unpriced) : "");

        if (PricesHere().GetValueOrDefault(mount.ItemId) is > 0 and var price)
            yield return Localizer.Format("BreedingSummaryPrice", Kamas(price));

        foreach (var (fuel, count) in plan.Fuels)
            yield return $"{count.ToString("N0", _culture)} × {_names!.Item(fuel.ItemId)}";

        yield return Localizer.Format("BreedingSummaryEstimate", options.Chance);
    }

    private string TimeOf(BreedingPlan plan)
    {
        return Localizer.Format("BreedingSummaryTime", plan.Duration < TimeSpan.FromDays(2) ? Localizer.Plural("DofusHours", (int)Math.Ceiling(plan.Duration.TotalHours)) : Localizer.Format("BreedingDays", plan.Duration.TotalDays.ToString("N0", _culture)));
    }

    private string Kamas(long amount)
    {
        return Localizer.Format("PricesKamas", amount.ToString("N0", _culture));
    }

    private string OwnedOf(Stable? stable, OwnedMount[] owned)
    {
        if (!HasCharacter)
            return Localizer["BreedingNobody"];

        if (stable is null)
            return Localizer["BreedingNothingRead"];

        return Localizer.Format("BreedingOwned", owned.Length, owned.Count(mount => mount.IsFertile), owned.Count(mount => mount.IsSterile), owned.Count(mount => mount.IsSenile))
            + " · " + (stable.At is { } at ? Localizer.Format("BreedingStableRead", at.ToLocalTime().ToString("g", _culture)) : Localizer["BreedingStableUnread"]);
    }

    partial void OnSpeciesIndexChanged(int value)
    {
        if (!_reading)
            Show();
    }

    partial void OnQueryChanged(string value)
    {
        Show();
    }

    partial void OnCountChanged(decimal? value)
    {
        Change();
    }

    partial void OnChanceChanged(decimal? value)
    {
        Change();
    }

    partial void OnPaddocksChanged(decimal? value)
    {
        Change();
    }

    partial void OnTierIndexChanged(int value)
    {
        Change();
    }

    partial void OnClonesChanged(bool value)
    {
        Change();
    }

    partial void OnBuysChanged(bool value)
    {
        Change();
    }

    // The nets and the fuels the plan takes, those of the bags and the bank left out.
    private IReadOnlyList<ItemAmount> Items(BreedingPlan plan)
    {
        var net = MountCapture.Nets.Single(net => net.Value.Race is null).Key;
        var bank = Character is { } character && _banks is not null && _banks.TryGet(character.Bot.Key.AccountId, character.Bot.State.ServerId, out var known) ? known : null;

        return
        [
            .. plan.Fuels.Select(fuel => (Item: fuel.Fuel.ItemId, fuel.Count)).Prepend((Item: net, Count: plan.Captures))
                .Select(need => (need.Item, Count: need.Count - (bank?.Items.GetValueOrDefault(need.Item) ?? 0) - (Character?.Bot.State.Inventory.Values.Where(stack => stack.ItemId == need.Item).Sum(stack => (long)stack.Quantity) ?? 0)))
                .Where(need => need.Count > 0)
                .Select(need => new ItemAmount(need.Item, (int)Math.Min(int.MaxValue, need.Count)))
        ];
    }

    [RelayCommand(CanExecute = nameof(NeedsCaptures))]
    private void Capture()
    {
        var species = Selected!.Mount.Species;
        var race = species switch
        {
            MountSpecies.Muldo => MountCapture.Muldos,
            MountSpecies.Volkorne => MountCapture.Volkornes,
            _ => MountCapture.Dragodindes,
        };
        var places = new List<int>();

        foreach (var subArea in _world?.Atlas.SubAreas.ToArray() ?? [])
        {
            if (_world!.Atlas.MonstersOf(subArea).ToArray().Any(id => _tables!.Monsters.TryGetMonster(id, out var monster) && monster.Race == race))
                places.Add(subArea.Id);
        }

        Make(FightingModule.ActivityId, Localizer.Format("BreedingProfileCapture", TypeName(Selected.Mount)), new FightSettings
        {
            Mode = FightMode.Chosen,
            Families = [race],
            Place = places.Count > 0 ? FightPlace.Chosen : FightPlace.Automatic,
            SubAreas = places,
            CaptureMounts = true,
            CaptureDragodindes = species is MountSpecies.Dragodinde,
            CaptureMuldos = species is MountSpecies.Muldo,
            CaptureVolkornes = species is MountSpecies.Volkorne,
            StopWithoutNet = true,
        });
    }

    [RelayCommand(CanExecute = nameof(NeedsItems))]
    private void Craft()
    {
        Make(CraftingModule.ActivityId, Localizer["BreedingProfileCraft"], new CraftSettings { Items = Items(_plan!) });
    }

    // It buys nothing until told to, in the profile.
    [RelayCommand(CanExecute = nameof(NeedsItems))]
    private void Buy()
    {
        Make(AuctionsModule.BuyActivityId, Localizer["BreedingProfileBuy"], new BuySettings { Items = Items(_plan!) });
    }

    private void Make(string activityId, string name, object settings)
    {
        if (_profiles.Activities.FirstOrDefault(choice => choice.Definition?.Id == activityId) is not { Definition: { } definition } activity)
            return;

        var free = name;

        for (var number = 2; _profiles.IsTaken(free, null); number++)
            free = $"{name} {number}";

        _profiles.Create(free, activity, definition.Settings.Write(settings));
    }
}
