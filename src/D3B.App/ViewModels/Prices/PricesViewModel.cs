using System.Collections.Frozen;
using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.App.Localization;
using D3B.App.ViewModels.Quests;
using D3B.Bot.Characters;
using D3B.Bot.Fighting;
using D3B.Bot.Prices;
using D3B.Data;
using D3B.Data.Jobs;
using D3B.Data.Texts;
using D3B.Data.World;
using D3B.Storage.Runs;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.App.ViewModels.Prices;

/// <summary>The prices' tab: what the items sell for and where they come from, and what an hour of fights brings by sub-area, measured or reckoned (D655).</summary>
internal sealed partial class PricesViewModel : ObservableObject
{
    // Longer lists are searched, not scrolled.
    private const int MostRows = 200;

    private static readonly TimeSpan _leastPlayed = TimeSpan.FromMinutes(10);

    private readonly BotsViewModel _bots;
    private readonly ProfilesViewModel _profiles;
    private readonly List<Known> _known = [];

    private IServiceProvider? _services;
    private PriceBook? _prices;
    private RunBook? _book;
    private FarmEstimator? _estimator;
    private GameTables? _tables;
    private GameWorld? _world;
    private GameTexts? _texts;
    private GameIcons? _icons;
    private CultureInfo? _culture;
    private FrozenDictionary<int, long>? _read;
    private CharacterKey? _chosen;
    private (CharacterKey Character, FrozenDictionary<int, long> Prices, int? Level)? _reckoned;
    private IReadOnlyList<FarmEstimate> _estimates = [];
    private (IReadOnlyList<FarmEstimate>, int, CharacterKey?, CultureInfo, FrozenDictionary<int, long>)? _shown;

    /// <summary>Gets the localizer.</summary>
    public Localizer Localizer { get; }

    /// <summary>Gets the items shown, the dearest first or those that rose the most.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<PriceItemViewModel> Items { get; private set; } = [];

    /// <summary>Gets the sub-areas shown, the most kamas an hour first.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<FarmZoneViewModel> Zones { get; private set; } = [];

    /// <summary>Gets the characters connected, whose stats the sub-areas are reckoned with.</summary>
    public ObservableCollection<QuestCharacterViewModel> Characters { get; } = [];

    /// <summary>Gets the character reckoned with.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCharacter))]
    public partial BotViewModel? Character { get; private set; }

    /// <summary>Gets or sets what the names must hold.</summary>
    [ObservableProperty]
    public partial string Query { get; set; } = "";

    /// <summary>Gets or sets whether only what a bot may farm shows.</summary>
    [ObservableProperty]
    public partial bool OnlyFarmed { get; set; } = true;

    /// <summary>Gets or sets whether the items that rose the most come first.</summary>
    [ObservableProperty]
    public partial bool RisingFirst { get; set; }

    /// <summary>Gets or sets whether the sub-areas open a few weeks a year show.</summary>
    [ObservableProperty]
    public partial bool ShowsSeasonal { get; set; }

    /// <summary>Gets whether the sub-areas show, rather than the items.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsItems))]
    public partial bool ShowsZones { get; private set; }

    /// <summary>Gets whether the sub-areas are being reckoned.</summary>
    [ObservableProperty]
    public partial bool IsReckoning { get; private set; }

    /// <summary>Gets whether prices are known.</summary>
    [ObservableProperty]
    public partial bool HasPrices { get; private set; }

    /// <summary>Gets when the prices were read, and the day they are compared with.</summary>
    [ObservableProperty]
    public partial string Summary { get; private set; } = "";

    /// <summary>Gets whether the items show.</summary>
    public bool ShowsItems => !ShowsZones;

    /// <summary>Gets whether a character is connected.</summary>
    public bool HasCharacter => Character is not null;

    /// <summary>Gets the reckoning under way, for the tests to wait on.</summary>
    internal Task Reckoning { get; private set; } = Task.CompletedTask;

    /// <summary>Initializes a new instance of the <see cref="PricesViewModel"/> class.</summary>
    /// <param name="localizer">The localizer.</param>
    /// <param name="bots">The bots, whose characters the sub-areas are reckoned with.</param>
    /// <param name="profiles">The profiles, which a sub-area makes one of.</param>
    public PricesViewModel(Localizer localizer, BotsViewModel bots, ProfilesViewModel profiles)
    {
        Localizer = localizer;
        _bots = bots;
        _profiles = profiles;
    }

    /// <summary>Reads what changed since: the prices, the sessions, the characters.</summary>
    /// <param name="services">The host's services, once it runs.</param>
    public void Refresh(IServiceProvider? services)
    {
        if (services is not null && _services is null)
        {
            _services = services;
            _prices = services.GetService<PriceBook>();
            _book = services.GetService<RunBook>();
            _tables = services.GetService<GameTables>();
            _world = services.GetService<GameWorld>();
            _texts = services.GetService<GameTexts>();
            _icons = GameIcons.Of(_tables);

            if (_tables is not null && _world is not null && services.GetService<D3B.Data.Maps.GameMaps>() is not null)
                _estimator = services.GetService<FarmEstimator>();
        }

        if (_prices is null || _tables is null)
            return;

        if (!ReferenceEquals(_read, _prices.Prices) || !Localizer.Culture.Equals(_culture))
        {
            _read = _prices.Prices;
            _culture = Localizer.Culture;
            HasPrices = _read.Count > 0;
            Summary = _prices.Day is not { } day ? ""
                : _prices.DayBefore is { } before ? Localizer.Format("PricesSince", day.ToString("d", _culture), before.ToString("d", _culture))
                : Localizer.Format("PricesOf", day.ToString("d", _culture));
            ReadItems(_prices, _tables);
            ShowItems();
        }

        ReadCharacters();

        if (ShowsZones)
        {
            Reckon();
            ShowZones();
        }
    }

    private void ReadItems(PriceBook prices, GameTables tables)
    {
        var skills = tables.Jobs.Skills.ToArray().Where(skill => skill.GatheredItemId != Skill.NoItem).GroupBy(skill => skill.GatheredItemId).ToDictionary(group => group.Key, group => group.MinBy(skill => skill.MinLevel));

        _known.Clear();

        foreach (var (id, price) in prices.Prices)
        {
            if (!tables.Items.TryGetItem(id, out var item))
                continue;

            var where = "";

            if (skills.TryGetValue(id, out var skill) && tables.Jobs.TryGetJob(skill.JobId, out var job))
                where = Localizer.Format("PricesGathered", Name(job.NameId, job.Id), skill.MinLevel);
            else if (_estimator?.BestDropOf(id) is { } drop && tables.Monsters.TryGetMonster(drop.MonsterId, out var monster))
                where = Localizer.Format("PricesDropped", Name(monster.NameId, monster.Id), drop.Chance.ToString("0.#", _culture), SubAreaName(drop.SubAreaId));

            _known.Add(new Known(id, Name(item.NameId, id), price, prices.Before.TryGetValue(id, out var before) && before > 0 ? ((double)price / before) - 1 : null, where));
        }
    }

    private void ShowItems()
    {
        var query = Query.Trim();
        var culture = Localizer.Culture;
        var found = _known.Where(item => (!OnlyFarmed || item.Where.Length > 0) && (query.Length is 0 || Holds(item.Name, query) || Holds(item.Where, query)));

        Items =
        [
            .. (RisingFirst ? found.Where(item => item.Change is not null).OrderByDescending(item => item.Change) : found.OrderByDescending(item => item.Price))
                .Take(MostRows)
                .Select(item => new PriceItemViewModel(
                    _icons?.Item(item.Id),
                    item.Name,
                    item.Where,
                    Localizer.Format("PricesKamas", item.Price.ToString("N0", culture)),
                    item.Change is { } change ? Percent(change) : "",
                    item.Change > 0.005,
                    item.Change < -0.005)),
        ];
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

    // Again only for another character, another level or new prices: a fight's spells move the characteristics all the time.
    private void Reckon()
    {
        if (_estimator is not { } estimator || Character?.Bot is not { } bot || IsReckoning || bot.State is not { Characteristics.IsEmpty: false, IsFighting: false } state || _read is not { Count: > 0 } prices)
            return;

        if (_reckoned is { } last && last.Character == bot.Key && ReferenceEquals(last.Prices, prices) && last.Level == state.Level)
            return;

        _reckoned = (bot.Key, prices, state.Level);
        Reckoning = ReckonAsync(estimator, state, prices);
    }

    private async Task ReckonAsync(FarmEstimator estimator, CharacterState state, FrozenDictionary<int, long> prices)
    {
        IsReckoning = true;

        try
        {
            _estimates = await Task.Run(() => estimator.Rank(state, prices, DateTimeOffset.UtcNow)).ConfigureAwait(true);
        }
        finally
        {
            IsReckoning = false;
        }

        ShowZones();
    }

    private void ShowZones()
    {
        if (_prices is null || _world is null || _culture is null)
            return;

        var shown = (_estimates, _book?.Version ?? 0, Character?.Bot.Key, _culture, _prices.Prices);

        if (_shown is { } before && before.Equals(shown))
            return;

        _shown = shown;

        var reckoned = _estimates.ToDictionary(estimate => estimate.SubAreaId);
        var rows = Measured(_prices, reckoned).ToDictionary(row => row.Id);

        foreach (var estimate in _estimates)
        {
            if (rows.ContainsKey(estimate.SubAreaId))
                continue;

            var fight = Localizer.Format("PricesFight", Math.Round(estimate.PerFight).ToString("N0", _culture), Math.Round(estimate.Fight.TotalSeconds));

            rows[estimate.SubAreaId] = Row(estimate.SubAreaId, estimate.PerHour, false, fight, estimate.Best.Select(best => best.ItemId), estimate.IsSeasonal);
        }

        Zones = [.. rows.Values.Where(row => ShowsSeasonal || !row.IsSeasonal || row.IsMeasured).OrderByDescending(row => row.PerHour)];
    }

    // What the sessions played there brought, the character's own when one is connected.
    private IEnumerable<FarmZoneViewModel> Measured(PriceBook prices, Dictionary<int, FarmEstimate> reckoned)
    {
        var own = Character?.Bot.Key;
        var runs = (_book?.Runs ?? []).Where(run => run.SubAreaId is not null && (own is not { } key || (run.AccountId == key.AccountId && run.CharacterId == key.CharacterId)));

        foreach (var place in runs.GroupBy(run => run.SubAreaId!.Value))
        {
            var played = TimeSpan.FromTicks(place.Sum(run => Math.Max(0, ((run.EndedAt ?? run.LastAt) - run.StartedAt).Ticks)));
            var kamas = place.Sum(run => run.Kamas + prices.WorthOf(run.Items));

            if (played < _leastPlayed || kamas <= 0)
                continue;

            var best = place.SelectMany(run => run.Items).GroupBy(pair => pair.Key).OrderByDescending(item => item.Sum(pair => pair.Value) * prices.Prices.GetValueOrDefault(item.Key)).Take(3).Select(item => item.Key);
            var detail = Localizer.Format("PricesPlayed", played.TotalHours.ToString("0.#", _culture), place.Sum(run => run.FightsWon).ToString("N0", _culture));

            yield return Row(place.Key, kamas / played.TotalHours, true, detail, best, reckoned.TryGetValue(place.Key, out var estimate) && estimate.IsSeasonal);
        }
    }

    private FarmZoneViewModel Row(int subArea, double perHour, bool isMeasured, string detail, IEnumerable<int> best, bool isSeasonal)
    {
        return new FarmZoneViewModel(
            subArea,
            SubAreaName(subArea),
            perHour,
            Localizer.Format("PricesPerHour", (Math.Round(perHour / 1_000) * 1_000).ToString("N0", _culture)),
            isMeasured,
            Localizer[isMeasured ? "PricesMeasured" : "PricesReckoned"],
            detail + " · " + string.Join(", ", best.Select(ItemName)),
            isSeasonal,
            Make);
    }

    private void Make(FarmZoneViewModel zone)
    {
        if (_world is null || !_world.Atlas.TryGetSubArea(zone.Id, out var subArea) || _profiles.Activities.FirstOrDefault(choice => choice.Definition?.Id == FightingModule.ActivityId) is not { Definition: { } definition } activity)
            return;

        var name = zone.Name;

        for (var number = 2; _profiles.IsTaken(name, null); number++)
            name = $"{zone.Name} {number}";

        _profiles.Create(name, activity, definition.Settings.Write(new FightSettings { Place = FightPlace.Chosen, Area = subArea.AreaId, SubAreas = [subArea.Id] }));
    }

    private bool Holds(string text, string query)
    {
        return Localizer.Culture.CompareInfo.IndexOf(text, query, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;
    }

    private string Percent(double change)
    {
        return change.ToString("+0.#%;-0.#%;0%", Localizer.Culture);
    }

    private string Name(int nameId, int id)
    {
        return _texts is not null && _texts.TryGet(Localizer.GameLanguage, nameId, out var name) ? name : $"#{id}";
    }

    private string ItemName(int id)
    {
        return _tables is not null && _tables.Items.TryGetItem(id, out var item) ? Name(item.NameId, id) : $"#{id}";
    }

    private string SubAreaName(int id)
    {
        return _world is not null && _world.Atlas.TryGetSubArea(id, out var subArea) ? Name(subArea.NameId, id) : $"#{id}";
    }

    private void ShowCharacter(BotViewModel bot)
    {
        _chosen = bot.Bot.Key;
        Characters.Clear();
        _estimates = [];
        Refresh(null);
    }

    partial void OnQueryChanged(string value)
    {
        ShowItems();
    }

    partial void OnOnlyFarmedChanged(bool value)
    {
        ShowItems();
    }

    partial void OnRisingFirstChanged(bool value)
    {
        ShowItems();
    }

    partial void OnShowsSeasonalChanged(bool value)
    {
        _shown = null;
        ShowZones();
    }

    [RelayCommand]
    private void ShowTab(bool zones)
    {
        ShowsZones = zones;
        Refresh(null);
    }

    private sealed record Known(int Id, string Name, long Price, double? Change, string Where);
}
