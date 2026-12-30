using System.Collections.Frozen;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.App.Localization;
using D3B.Bot.Banks;
using D3B.Bot.Prices;
using D3B.Bot.Runtime;
using D3B.Bot.Smithmagic;
using D3B.Data;
using D3B.Data.Texts;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.App.ViewModels.Smithmagic;

/// <summary>The items worth crushing: those whose runes pay from the lowest coefficient first (D690).</summary>
/// <remarks>The coefficient is the server's, shown by the crusher alone and lower each time an item is crushed: the page says from which one an item pays, and what it brings at the one seen.</remarks>
internal sealed partial class CrushViewModel : ObservableObject
{
    private const int HighestLevel = 200;
    private const int MostShown = 200;

    private GameTables? _tables;
    private SmithmagicNames? _names;
    private GameIcons? _icons;
    private PriceBook? _prices;
    private BankLedger? _banks;
    private RuneBook? _runes;
    private BotActor? _bot;
    private (object? Prices, CultureInfo Culture, object? Inventory, object? Bank)? _shown;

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

    /// <summary>Gets or sets the coefficient the crusher shows, in percent.</summary>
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

    /// <summary>Gets whether the items that bring the most come first, rather than those that pay the soonest.</summary>
    [ObservableProperty]
    public partial bool IsByGain { get; private set; }

    /// <summary>Gets where the items come from.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBought), nameof(IsCrafted), nameof(IsHeld))]
    public partial CrushSource Source { get; private set; } = CrushSource.Bought;

    /// <summary>Gets whether the items are bought.</summary>
    public bool IsBought => Source is CrushSource.Bought;

    /// <summary>Gets whether the items are crafted.</summary>
    public bool IsCrafted => Source is CrushSource.Crafted;

    /// <summary>Gets whether the items are the character's.</summary>
    public bool IsHeld => Source is CrushSource.Held;

    /// <summary>Gets whether an item is shown.</summary>
    public bool HasSelected => Selected is not null;

    /// <summary>Gets whether nothing is to crush.</summary>
    public bool IsEmpty => Items.Count is 0;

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
            _icons = GameIcons.Of(tables);
            _prices = services.GetService<PriceBook>();
            _banks = services.GetService<BankLedger>();
            _runes = new RuneBook(tables);
        }

        _bot = bot;

        object? bank = IsHeld && bot is not null && _banks is not null && _banks.TryGet(bot.Key.AccountId, out var known) ? known : null;
        var shown = ((object?)_prices?.Prices, Localizer.Culture, IsHeld ? (object?)bot?.State.Inventory : null, bank);

        if (_tables is null || (_shown is { } before && before.Equals(shown)))
            return;

        _shown = shown;
        Read();
    }

    private void Read()
    {
        if (_tables is not { } tables || _runes is null || _names is null)
            return;

        var prices = _prices?.Prices ?? FrozenDictionary<int, long>.Empty;
        var held = IsHeld ? HeldItems() : null;
        var found = new List<(int Id, CrushEstimate Estimate, long Cost, string Name, int Level, int TypeId, double BreakEven)>();

        foreach (var item in tables.Items.Items.ToArray())
        {
            if (item.Level < (LeastLevel ?? 1) || item.Level > (MostLevel ?? HighestLevel) || held?.Contains(item.Id) == false)
                continue;

            if (_runes.CrushOf(item.Id, prices) is not { } estimate)
                continue;

            var price = prices.GetValueOrDefault(item.Id);
            var cost = IsCrafted ? CraftCost.Of(tables.Recipes, item.Id, prices) ?? 0 : price;

            if (cost <= 0)
                continue;

            var name = _names.Item(item.Id);

            if (Query.Length is 0 || name.Contains(Query, StringComparison.CurrentCultureIgnoreCase))
                found.Add((item.Id, estimate, cost, name, item.Level, item.TypeId, estimate.BreakEven(cost)));
        }

        var chosen = Selected?.ItemId;

        Items =
        [
            .. found.OrderBy(row => IsByGain ? row.Cost - row.Estimate.Worth : row.BreakEven).Take(MostShown).Select(row => new CrushItemViewModel(
                row.Id,
                row.Estimate,
                row.Cost,
                _icons?.Item(row.Id),
                row.Name,
                Localizer.Format("CrushItemDetail", tables.Items.TryGetType(row.TypeId, out var type) ? _names.Text(type.NameId, row.TypeId) : "", row.Level, row.Cost.ToString("N0", Localizer.Culture)),
                Localizer.Format("CrushFrom", Math.Ceiling(row.BreakEven).ToString("N0", Localizer.Culture)),
                Localizer.Format("CrushGain", Math.Round(row.Estimate.Worth - row.Cost).ToString("+#,0;-#,0;0", Localizer.Culture)),
                Show)),
        ];
        Show(Items.FirstOrDefault(row => row.ItemId == chosen) ?? (Items.Count > 0 ? Items[0] : null));
    }

    private HashSet<int> HeldItems()
    {
        var held = new HashSet<int>();

        if (_bot is null)
            return held;

        held.UnionWith(_bot.State.Inventory.Values.Where(item => !item.IsWorn).Select(item => item.ItemId));

        if (_banks is not null && _banks.TryGet(_bot.Key.AccountId, out var bank))
            held.UnionWith(bank.Items.Keys);

        return held;
    }

    private void Show(CrushItemViewModel? row)
    {
        foreach (var item in Items)
            item.IsSelected = item == row;

        Selected = row;
        Reckon();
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
        var worth = row.Estimate.Worth * share;
        var gain = worth - row.Cost;

        FocusText = row.Estimate.Focus is { } focus ? Localizer.Format("CrushFocus", _names.Effect(focus)) : Localizer["CrushNoFocus"];
        IsPaying = gain > 0;
        ResultText = Localizer.Format("CrushResult", Math.Round(worth).ToString("N0", culture), row.Cost.ToString("N0", culture), Math.Round(gain).ToString("+#,0;-#,0;0", culture));
        Runes =
        [
            .. row.Estimate.Runes.Select(rune => new SmithmagicStepViewModel(
                _icons?.Item(rune.Rune.ItemId),
                $"{(rune.Count * share).ToString(rune.Count * share < 10 ? "0.#" : "N0", culture)} × {_names.Item(rune.Rune.ItemId)}",
                _names.Effect(rune.Rune.EffectId),
                Localizer.Format("PricesKamas", Math.Round(rune.Worth * share).ToString("N0", culture)))),
        ];
    }

    partial void OnCoefficientChanged(int? value)
    {
        Reckon();
    }

    partial void OnQueryChanged(string value)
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
    private void Sort(bool byGain)
    {
        IsByGain = byGain;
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
