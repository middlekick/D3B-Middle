using System.Globalization;
using Avalonia;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.App.Localization;
using D3B.App.ViewModels.Jobs;
using D3B.App.ViewModels.Prices;
using D3B.Bot.Banks;
using D3B.Bot.Auctions;
using D3B.Bot.Crafting;
using D3B.Bot.Prices;
using D3B.Bot.Runtime;
using D3B.Bot.Smithmagic;
using D3B.Bot.Stocks;
using D3B.Data;
using D3B.Data.Maps;
using D3B.Data.Texts;
using D3B.Data.World;
using D3B.Storage.Ledgers;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.App.ViewModels.Smithmagic;

/// <summary>The items worth crushing: those whose runes pay from the lowest coefficient first (D690).</summary>
/// <remarks>The coefficient is the server's, shown by the crusher alone and lower each time an item is crushed: the page says from which one an item pays, and what it brings at the one seen.</remarks>
internal sealed partial class CrushViewModel : ObservableObject
{
    private const int HighestLevel = 200;
    private const int MostShown = 200;
    private const int MostLines = 30;

    // Under this many, a curve says nothing of where the coefficient goes.
    private const int FewPoints = 3;

    // Each item crushed on the server moves it: past that, it is no longer counted on (D818).
    private static readonly TimeSpan _old = TimeSpan.FromDays(7);

    // What the sale of the runes leaves once the auction house took its tax (D791).
    private const double Kept = 1 - AuctionHouses.Tax;

    private GameTables? _tables;
    private SmithmagicNames? _names;
    private GameIcons? _icons;
    private PriceBook? _prices;
    private BankLedger? _banks;
    private StockGuard? _guard;
    private CrushBook? _crushes;
    private CraftBook? _crafts;
    private OperationBook? _operations;
    private ItemOrigins? _origins;
    private TimeProvider _time = TimeProvider.System;
    private RuneBook? _runes;
    private PaidPrices _paid = new(null, new PriceBook());
    private BotActor? _bot;
    private (object? Prices, CultureInfo Culture, object? Inventory, object? Bank, object? Crushes, (object? Shared, int? Operations, object? Crafts) Others)? _shown;

    /// <summary>Gets the app's texts.</summary>
    public Localizer Localizer { get; }

    /// <summary>Gets the items, the one that pays the soonest first.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    public partial IReadOnlyList<CrushItemViewModel> Items { get; private set; } = [];

    /// <summary>Gets the item whose runes show.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelected))]
    public partial CrushItemViewModel? Selected { get; private set; }

    /// <summary>Gets the runes the item shown gives at the coefficient given.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<SmithmagicStepViewModel> Runes { get; private set; } = [];

    /// <summary>Gets what to focus on.</summary>
    [ObservableProperty]
    public partial string FocusText { get; private set; } = "";

    /// <summary>Gets what the item costs, what its runes sell for and what is left.</summary>
    [ObservableProperty]
    public partial string ResultText { get; private set; } = "";

    /// <summary>Gets whether crushing pays at the coefficient given.</summary>
    [ObservableProperty]
    public partial bool IsPaying { get; private set; }

    /// <summary>Gets the last times the item shown was crushed, the last first.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLines))]
    public partial IReadOnlyList<CrushLineViewModel> Lines { get; private set; } = [];

    /// <summary>Gets the coefficients seen for the item shown, as shares of the field.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCurve))]
    public partial IReadOnlyList<Point> Points { get; private set; } = [];

    /// <summary>Gets what the curve tells, and from how many readings.</summary>
    [ObservableProperty]
    public partial string CurveText { get; private set; } = "";

    /// <summary>Gets the professions that craft the items, everything first.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<PriceChoiceViewModel> Jobs { get; private set; } = [];

    /// <summary>Gets or sets the profession whose items show.</summary>
    [ObservableProperty]
    public partial PriceChoiceViewModel? Job { get; set; }

    /// <summary>Gets what every item crushed on this server brought.</summary>
    [ObservableProperty]
    public partial string TotalText { get; private set; } = "";

    /// <summary>Gets or sets the coefficient the crusher shows, in percent; the last known one until another is typed.</summary>
    [ObservableProperty]
    public partial int? Coefficient { get; set; } = 100;

    /// <summary>Gets or sets the text the items are searched by.</summary>
    [ObservableProperty]
    public partial string Query { get; set; } = "";

    /// <summary>Gets or sets the lowest level shown.</summary>
    [ObservableProperty]
    public partial int? LeastLevel { get; set; } = 1;

    /// <summary>Gets or sets the highest level shown.</summary>
    [ObservableProperty]
    public partial int? MostLevel { get; set; } = HighestLevel;

    /// <summary>Gets how the items are ranked.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSafest), nameof(IsRichest), nameof(IsBest), nameof(IsOnlyKnown), nameof(EmptyText))]
    public partial CrushOrder Order { get; private set; }

    /// <summary>Gets where the items come from.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBought), nameof(IsCrafted), nameof(IsHeld), nameof(IsDropped), nameof(EmptyText))]
    public partial CrushSource Source { get; private set; } = CrushSource.Bought;

    /// <summary>Gets whether the items are bought.</summary>
    public bool IsBought => Source is CrushSource.Bought;

    /// <summary>Gets whether the items are crafted.</summary>
    public bool IsCrafted => Source is CrushSource.Crafted;

    /// <summary>Gets whether the items are the character's.</summary>
    public bool IsHeld => Source is CrushSource.Held;

    /// <summary>Gets whether the items are dropped by monsters.</summary>
    public bool IsDropped => Source is CrushSource.Dropped;

    /// <summary>Gets whether those that pay the soonest come first.</summary>
    public bool IsSafest => Order is CrushOrder.Safest;

    /// <summary>Gets whether those that bring the most come first.</summary>
    public bool IsRichest => Order is CrushOrder.Richest;

    /// <summary>Gets whether those that bring the most for what they cost come first.</summary>
    public bool IsBest => Order is CrushOrder.Best;

    /// <summary>Gets whether two coefficients or more are known.</summary>
    public bool HasCurve => Points.Count > 1;

    /// <summary>Gets whether only those whose coefficient is known show.</summary>
    public bool IsOnlyKnown => Order is CrushOrder.Known;

    /// <summary>Gets why no item shows.</summary>
    public string EmptyText => Localizer[IsOnlyKnown ? "CrushNoneKnown" : IsDropped ? "CrushNoneDropped" : "CrushNothing"];

    /// <summary>Gets whether the item shown was crushed before.</summary>
    public bool HasLines => Lines.Count > 0;

    /// <summary>Gets whether an item is shown.</summary>
    public bool HasSelected => Selected is not null;

    /// <summary>Gets whether nothing is to crush.</summary>
    public bool IsEmpty => Items.Count is 0;

    private int ServerHere => _bot?.State.ServerId ?? _prices?.Server ?? 0;

    /// <summary>Initializes a new instance of the <see cref="CrushViewModel"/> class.</summary>
    /// <param name="localizer">The app's texts.</param>
    public CrushViewModel(Localizer localizer)
    {
        Localizer = localizer;
    }

    /// <summary>Reads the items again, once the prices, the language or what the character holds changed.</summary>
    /// <param name="services">The host's services, once it runs.</param>
    /// <param name="bot">The character whose items may be crushed.</param>
    public void Refresh(IServiceProvider? services, BotActor? bot)
    {
        if (services is not null && _tables is null && services.GetService<GameTables>() is { } tables)
        {
            _tables = tables;
            _names = new SmithmagicNames(Localizer, tables, services.GetService<GameTexts>());
            _crushes = services.GetService<CrushBook>();
            _crafts = services.GetService<CraftBook>();
            _operations = services.GetService<OperationBook>();
            _time = services.GetService<TimeProvider>() ?? TimeProvider.System;
            _origins = new ItemOrigins(Localizer, tables, services.GetService<GameTexts>(), services.GetService<GameWorld>(), services.GetService<GameMaps>() is null ? null : services.GetService<FarmEstimator>());
            _icons = GameIcons.Of(tables);
            _prices = services.GetService<PriceBook>();
            _banks = services.GetService<BankLedger>();
            _guard = services.GetService<StockGuard>();
            _runes = new RuneBook(tables);
        }

        _bot = bot;

        object? bank = IsHeld && bot is not null && _banks is not null && _banks.TryGet(bot.Key.AccountId, bot.State.ServerId, out var known) ? known : null;
        var shown = ((object?)_prices?.For(ServerHere), Localizer.Culture, IsHeld ? bot?.State.Inventory : IsDropped ? (object?)bot?.State.Level : null, (bank, _guard?.Version), (object?)_crushes?.All, ((object?)_prices?.Shared.Sources, _operations?.Version, (object?)_crafts?.All));

        if (_tables is null || (_shown is { } before && before.Equals(shown)))
            return;

        if (_shown is not { } last || !Equals(last.Culture, Localizer.Culture))
            ReadJobs(_tables);

        _shown = shown;
        Read();
    }

    private void ReadJobs(GameTables tables)
    {
        var chosen = Job?.Id ?? PriceChoiceViewModel.Everything;
        var jobs = tables.Recipes.Lines.ToArray().Where(line => _runes!.JobOf(line.ItemId) is not null).Select(line => line.JobId).Distinct();

        Jobs = [new PriceChoiceViewModel(PriceChoiceViewModel.Everything, Localizer["CrushEveryJob"]), .. jobs.Select(id => new PriceChoiceViewModel(id, tables.Jobs.TryGetJob(id, out var job) ? _names!.Text(job.NameId, id) : $"#{id}")).OrderBy(job => job.Name, StringComparer.Create(Localizer.Culture, true))];
        Job = Jobs.FirstOrDefault(job => job.Id == chosen) ?? Jobs[0];
    }

    private void Read()
    {
        if (_tables is not { } tables || _runes is null || _names is null)
            return;

        if (_prices is not null)
            _paid = new PaidPrices(_operations, _prices);

        var prices = (_prices?.For(ServerHere) ?? PriceSheet.Empty).Prices;
        var held = IsHeld ? HeldItems() : null;
        var crushed = Crushed();
        var last = crushed.Where(crush => crush.Percent is not null).GroupBy(crush => crush.ItemId).ToDictionary(group => group.Key, group => group.Last());
        var found = new List<(int Id, CrushEstimate Estimate, long Cost, string Name, int Level, int TypeId, double BreakEven, CrushKnown Known, double Gain, double Chance, string From)>();

        foreach (var item in tables.Items.Items.ToArray())
        {
            if (item.Level < (LeastLevel ?? 1) || item.Level > (MostLevel ?? HighestLevel) || held?.Contains(item.Id) == false)
                continue;

            if (Job is { Id: not PriceChoiceViewModel.Everything and var jobId } && (tables.Recipes.LinesOf(item.Id) is not { Length: > 0 } recipe || recipe[0].JobId != jobId))
                continue;

            if (_runes.CrushOf(item.Id, prices) is not { } estimate)
                continue;

            var known = KnownOf(item.Id, last.GetValueOrDefault(item.Id));

            if (IsOnlyKnown && !known.IsKnown)
                continue;

            var drop = IsDropped ? _origins?.DropOf(item.Id, _bot?.State.Level ?? HighestLevel) : null;

            if (IsDropped && drop is null)
                continue;

            var price = prices.GetValueOrDefault(item.Id);
            var cost = IsCrafted ? CraftCost.Of(tables.Recipes, item.Id, prices) ?? 0 : price;

            if (cost <= 0)
                continue;

            var name = _names.Item(item.Id);

            if (Query.Length is 0 || name.Contains(Query, StringComparison.CurrentCultureIgnoreCase))
                found.Add((item.Id, estimate, cost, name, item.Level, item.TypeId, estimate.BreakEven(cost) / Kept, known, (estimate.Worth * Kept * (known.Percent ?? 100) / 100) - cost, drop?.Chance ?? 1, drop?.Text ?? ""));
        }

        var chosen = Selected?.ItemId;

        Items =
        [
            // What is dropped rarely is seldom crushed: its gain counts as often as a monster gives it.
            .. found.OrderBy(row => IsSafest ? row.BreakEven : IsBest ? -row.Gain / row.Cost : -row.Gain * row.Chance).Take(MostShown).Select(row => new CrushItemViewModel(
                row.Id,
                row.Estimate,
                row.Cost,
                _icons?.Item(row.Id),
                row.Name,
                Localizer.Format(IsDropped ? "CrushItemSold" : "CrushItemDetail", tables.Items.TryGetType(row.TypeId, out var type) ? _names.Text(type.NameId, row.TypeId) : "", row.Level, row.Cost.ToString("N0", Localizer.Culture)) + (row.From.Length > 0 ? " · " + row.From : ""),
                Localizer.Format("CrushFrom", Math.Ceiling(row.BreakEven).ToString("N0", Localizer.Culture)),
                Localizer.Format("CrushGain", Signed(row.Gain), Percent(row.Known.Percent ?? 100)),
                row.Known,
                Show)),
        ];

        var gains = crushed.Select(crush => GainOf(crush).Gain).OfType<long>().ToList();

        TotalText = gains.Count > 0 ? Localizer.Plural("CrushTotalCount", gains.Count) + " · " + Localizer.Format("CrushTotalGain", Signed(gains.Sum())) : "";
        Show(Items.FirstOrDefault(row => row.ItemId == chosen) ?? (Items.Count > 0 ? Items[0] : null));
    }

    // What the runes leave once sold, less what the item really cost: bought, crafted, or else its price of that day (D791).
    private (long? Gain, bool IsPaid) GainOf(Crush crush)
    {
        var cost = _prices is null || _tables is null ? null : _paid.CostOf(crush.ServerId, crush.ItemId, crush.At, _tables.Recipes, _crafts);

        return cost is { IsPaid: true } paid ? ((long)Math.Round((crush.Worth * Kept) - (paid.Price * crush.Count)), true)
            : crush.Gain is null ? (null, false)
            : ((long)Math.Round((crush.Worth * Kept) - crush.Price), false);
    }

    // Those of the character's server, else of the one whose prices show: a coefficient is a server's.
    private List<Crush> Crushed()
    {
        return [.. (_crushes?.All ?? []).Where(crush => crush.ServerId == ServerHere)];
    }

    // The last one, whoever saw it: it moves with each item crushed on the server.
    private CrushKnown KnownOf(int itemId, Crush? own)
    {
        var now = _time.GetUtcNow();

        if (_prices?.Shared.CrushOf(ServerHere, itemId) is { } shared && (own is null || shared.At > own.At))
            return Known(shared.Percent, shared.At, Localizer.Plural("CrushByOthers", shared.Sources) + " · ");

        return own?.Percent is { } percent ? Known(percent, own.At, "") : new CrushKnown(null, Localizer["CrushUnknown"], "");

        CrushKnown Known(double percent, DateTimeOffset at, string by)
        {
            var isOld = now - at > _old;

            return new CrushKnown(isOld ? null : percent, PercentText(percent), by + Ago.Of(Localizer, "Ago", at, now) + (isOld ? " · " + Localizer["CrushTooOld"] : ""));
        }
    }

    private string Percent(double percent)
    {
        return Math.Round(percent).ToString("N0", Localizer.Culture);
    }

    private string PercentText(double percent)
    {
        return Localizer.Format("CrushPercent", Percent(percent));
    }

    private string Signed(double value)
    {
        return Math.Round(value).ToString("+#,0;-#,0;0", Localizer.Culture);
    }

    private HashSet<int> HeldItems()
    {
        var held = new HashSet<int>();

        if (_bot is null)
            return held;

        held.UnionWith(_bot.State.Inventory.Values.Where(item => !item.IsWorn).Select(item => item.ItemId));

        if (_banks is not null && _banks.TryGet(_bot.Key.AccountId, _bot.State.ServerId, out var bank))
            held.UnionWith(bank.Items.Keys);

        // Crushing an item the owner's rules hold back is not to be suggested (D750).
        if (_guard is { Rules.IsEmpty: false } guard)
            held.RemoveWhere(item => guard.Spare(_bot.State, item, StockUse.Other, null) <= 0);

        return held;
    }

    private void Show(CrushItemViewModel? row)
    {
        foreach (var item in Items)
            item.IsSelected = item == row;

        // What was typed stays while the same item shows and no other coefficient came.
        if (row?.ItemId != Selected?.ItemId || row?.Known.Percent != Selected?.Known.Percent)
            Coefficient = (int)Math.Round(row?.Known.Percent ?? 100);

        Selected = row;
        Reckon();
        ReadLines();
    }

    private void Reckon()
    {
        if (Selected is not { } row || _names is null)
        {
            Runes = [];
            FocusText = "";
            ResultText = "";
            IsPaying = false;

            return;
        }

        var culture = Localizer.Culture;
        var share = (Coefficient ?? 0) / 100.0;
        var worth = row.Estimate.Worth * Kept * share;
        var gain = worth - row.Cost;

        FocusText = row.Estimate.Focus is { } focus ? Localizer.Format("CrushFocus", _names.Effect(focus)) : Localizer["CrushNoFocus"];
        IsPaying = gain > 0;
        ResultText = Localizer.Format("CrushResult", Math.Round(worth).ToString("N0", culture), row.Cost.ToString("N0", culture), Signed(gain));
        Runes =
        [
            .. row.Estimate.Runes.Select(rune => new SmithmagicStepViewModel(
                _icons?.Item(rune.Rune.ItemId),
                $"{(rune.Count * share).ToString(rune.Count * share < 10 ? "0.#" : "N0", culture)} × {_names.Item(rune.Rune.ItemId)}",
                share > 0 && rune is { Count: > 0, Worth: > 0 }
                    ? Localizer.Format("CrushRuneCost", _names.Effect(rune.Rune.EffectId), (row.Cost * rune.Worth / row.Estimate.Worth / (rune.Count * share)).ToString("#,0.#", culture), (rune.Worth / rune.Count).ToString("#,0.#", culture))
                    : _names.Effect(rune.Rune.EffectId),
                Localizer.Format("PricesKamas", Math.Round(rune.Worth * share).ToString("N0", culture)))),
        ];
    }

    private void ReadLines()
    {
        var lines = new List<CrushLineViewModel>();
        double? before = null;

        foreach (var crush in Crushed().Where(crush => crush.ItemId == Selected?.ItemId))
        {
            var percent = crush.Percent is not { } now ? Localizer["CrushUnknown"]
                : before is { } earlier && Math.Round(now - earlier) is not 0 ? Localizer.Format("CrushMoved", Percent(now), Signed(now - earlier))
                : PercentText(now);

            var (gain, isPaid) = GainOf(crush);

            before = crush.Percent ?? before;
            lines.Add(new CrushLineViewModel(
                percent,
                Ago.Of(Localizer, "Ago", crush.At, _time.GetUtcNow()),
                Localizer.Format("CrushRunes", crush.Worth.ToString("N0", Localizer.Culture)),
                gain is { } brought ? Localizer.Format("PricesKamas", Signed(brought)) + (isPaid ? " · " + Localizer["CrushPaid"] : "") : Localizer["CrushNoPrice"],
                gain > 0,
                gain < 0));
        }

        Lines = [.. lines.AsEnumerable().Reverse().Take(MostLines)];
        Trace();
    }

    // Two readings are two readings: only from three on is it said where the coefficient goes.
    private void Trace()
    {
        var seen = Crushed().Where(crush => crush.ItemId == Selected?.ItemId && crush.Percent is not null).Select(crush => (crush.At, Percent: crush.Percent!.Value)).ToList();

        if (seen.Count < 2)
        {
            Points = [];
            CurveText = "";

            return;
        }

        var (least, most, last) = (seen.Min(read => read.Percent), seen.Max(read => read.Percent), seen[^1].Percent);
        var (start, span) = (seen[0].At, seen[^1].At - seen[0].At);
        var mean = seen.SkipLast(1).Average(read => read.Percent);

        Points = [.. seen.Select((read, index) => new Point(span > TimeSpan.Zero ? (read.At - start) / span : index / (seen.Count - 1.0), most > least ? (read.Percent - least) / (most - least) : 0.5))];
        CurveText = Localizer.Format("CrushCurve", Percent(least), Percent(most), Ago.Of(Localizer, "Ago", start, _time.GetUtcNow())) + " · "
            + (seen.Count < FewPoints ? Localizer["CrushCurveFew"] : Localizer[last > mean * 1.1 ? "CrushCurveUp" : last < mean * 0.9 ? "CrushCurveDown" : "CrushCurveFlat"]);
    }

    partial void OnCoefficientChanged(int? value)
    {
        Reckon();
    }

    partial void OnQueryChanged(string value)
    {
        Read();
    }

    partial void OnJobChanged(PriceChoiceViewModel? value)
    {
        Read();
    }

    partial void OnLeastLevelChanged(int? value)
    {
        Read();
    }

    partial void OnMostLevelChanged(int? value)
    {
        Read();
    }

    [RelayCommand]
    private void Sort(CrushOrder order)
    {
        Order = order;
        Read();
    }

    [RelayCommand]
    private void ShowSource(CrushSource source)
    {
        Source = source;
        Refresh(null, _bot);
        Read();
    }
}
