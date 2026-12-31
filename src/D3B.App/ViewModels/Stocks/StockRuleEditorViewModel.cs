using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.App.Localization;
using D3B.App.ViewModels.Statistics;
using D3B.Bot.Stocks;

namespace D3B.App.ViewModels.Stocks;

/// <summary>What keeps an item from leaving, chosen from its row (D750).</summary>
internal sealed partial class StockRuleEditorViewModel : ObservableObject
{
    private const string WholeType = "type";
    private const string Everywhere = "0";

    private readonly int _itemId;
    private readonly int _typeId;
    private readonly int _serverId;
    private readonly IReadOnlyList<StatisticsOptionViewModel> _characters;
    private readonly Localizer _localizer;
    private readonly Func<StockRule, Task> _add;

    /// <summary>Gets what may be asked: protect the item or its type, keep a quantity, reserve one.</summary>
    public IReadOnlyList<StatisticsOptionViewModel> Kinds { get; }

    /// <summary>Gets or sets what is asked.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasQuantity), nameof(IsReservation))]
    public partial StatisticsOptionViewModel? Kind { get; set; }

    /// <summary>Gets where it may hold.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<StatisticsOptionViewModel> Places { get; private set; } = [];

    /// <summary>Gets or sets where it holds.</summary>
    [ObservableProperty]
    public partial StatisticsOptionViewModel? Place { get; set; }

    /// <summary>Gets what a reservation may be for: the crafts, the quests, an aim, one profile.</summary>
    public IReadOnlyList<StatisticsOptionViewModel> Uses { get; }

    /// <summary>Gets or sets what the reservation is for.</summary>
    [ObservableProperty]
    public partial StatisticsOptionViewModel? Use { get; set; }

    /// <summary>Gets or sets how many are kept.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddCommand))]
    public partial decimal? Quantity { get; set; } = 1;

    /// <summary>Gets whether a quantity is asked.</summary>
    public bool HasQuantity => Kind?.Key is nameof(StockRuleKind.Keep) or nameof(StockRuleKind.Reserve);

    /// <summary>Gets whether a use is asked.</summary>
    public bool IsReservation => Kind?.Key is nameof(StockRuleKind.Reserve);

    /// <summary>Initializes a new instance of the <see cref="StockRuleEditorViewModel"/> class.</summary>
    /// <param name="localizer">The app's texts.</param>
    /// <param name="itemId">The item.</param>
    /// <param name="type">Its type and the type's name; 0 when unknown.</param>
    /// <param name="serverId">The server shown.</param>
    /// <param name="characters">The server's characters, by id.</param>
    /// <param name="profiles">The profiles' names.</param>
    /// <param name="add">Adds the rule made.</param>
    public StockRuleEditorViewModel(Localizer localizer, int itemId, (int Id, string Name) type, int serverId, IReadOnlyList<StatisticsOptionViewModel> characters, IEnumerable<string> profiles, Func<StockRule, Task> add)
    {
        _localizer = localizer;
        _itemId = itemId;
        _typeId = type.Id;
        _serverId = serverId;
        _characters = characters;
        _add = add;
        Kinds =
        [
            new(nameof(StockRuleKind.Protect), localizer["RuleProtect"]),
            .. type.Id is 0 ? Array.Empty<StatisticsOptionViewModel>() : [new(WholeType, localizer.Format("RuleProtectType", type.Name))],
            new(nameof(StockRuleKind.Keep), localizer["RuleKeep"]),
            new(nameof(StockRuleKind.Reserve), localizer["RuleReserve"]),
        ];
        Uses =
        [
            .. new[] { StockUse.Craft, StockUse.Quest, StockUse.Other }.Select(use => new StatisticsOptionViewModel($"{use}", localizer[$"RuleUse{use}"])),
            .. profiles.Distinct().Order(StringComparer.Create(localizer.Culture, true)).Select(name => new StatisticsOptionViewModel(":" + name, localizer.Format("RuleUseProfile", name))),
        ];
        Use = Uses[0];
        Kind = Kinds[0];
    }

    partial void OnKindChanged(StatisticsOptionViewModel? value)
    {
        // A quantity is the server's: what its characters hold together.
        Places =
        [
            new($"{_serverId}", _localizer["RuleHere"]),
            new(Everywhere, _localizer["RuleEverywhere"]),
            .. HasQuantity ? [] : _characters.Select(character => new StatisticsOptionViewModel(":" + character.Key, _localizer.Format("RuleCharacter", character.Name))),
        ];
        Place = Places[0];
        AddCommand.NotifyCanExecuteChanged();
    }

    private bool CanAdd()
    {
        return !HasQuantity || Quantity is >= 1;
    }

    [RelayCommand(CanExecute = nameof(CanAdd))]
    private Task AddAsync()
    {
        var isType = Kind?.Key is WholeType;
        var place = Place?.Key ?? Everywhere;
        var use = Use?.Key ?? nameof(StockUse.Other);
        var isProfile = IsReservation && use.StartsWith(':');

        return _add(new StockRule(
            isType ? StockRuleKind.Protect : Enum.Parse<StockRuleKind>(Kind!.Key!),
            isType ? 0 : _itemId,
            isType ? _typeId : 0,
            place.StartsWith(':') ? _serverId : int.Parse(place, CultureInfo.InvariantCulture),
            place.StartsWith(':') ? long.Parse(place.AsSpan(1), CultureInfo.InvariantCulture) : 0,
            HasQuantity ? (long)Quantity!.Value : 0,
            IsReservation && !isProfile ? Enum.Parse<StockUse>(use) : StockUse.Other,
            isProfile ? use[1..] : null,
            default));
    }
}
