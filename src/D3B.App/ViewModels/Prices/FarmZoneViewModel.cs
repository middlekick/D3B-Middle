using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace D3B.App.ViewModels.Prices;

/// <summary>A sub-area or a dungeon of the prices' tab, by what an hour of fights brings there (D655, D685).</summary>
internal sealed partial class FarmZoneViewModel : ObservableObject
{
    private readonly Action<FarmZoneViewModel> _make;

    /// <summary>Gets the sub-area, a dungeon's first.</summary>
    public required int Id { get; init; }

    /// <summary>Gets the dungeon, or <see langword="null"/> for a sub-area of the open world.</summary>
    public int? DungeonId { get; init; }

    /// <summary>Gets whether it is a dungeon.</summary>
    public bool IsDungeon => DungeonId is not null;

    /// <summary>Gets its name.</summary>
    public required string Name { get; init; }

    /// <summary>Gets its level.</summary>
    public int Level { get; init; }

    /// <summary>Gets its level, as written.</summary>
    public string LevelText { get; init; } = "";

    /// <summary>Gets the kamas an hour, by which the rows are ordered.</summary>
    public required double PerHour { get; init; }

    /// <summary>Gets <see cref="PerHour"/>, as written.</summary>
    public string PerHourText { get; init; } = "";

    /// <summary>Gets its part of the best row's kamas an hour, from 0 to 100.</summary>
    [ObservableProperty]
    public partial double Share { get; set; }

    /// <summary>Gets what the place is ranked by when kamas are wanted: what it brought, or less when it was hardly played (D780).</summary>
    public required double Ranked { get; set; }

    /// <summary>Gets what its other figures are multiplied by to rank it: less than one when it was hardly played.</summary>
    public double Weight { get; set; } = 1;

    /// <summary>Gets how far its figures can be believed.</summary>
    public ZoneTrust Trust { get; set; }

    /// <summary>Gets the trust, in words.</summary>
    public string TrustText { get; set; } = "";

    /// <summary>Gets what makes that trust.</summary>
    public string TrustTip { get; set; } = "";

    /// <summary>Gets a value indicating whether it was played too little to be believed.</summary>
    public bool IsFragile => Trust is ZoneTrust.Fragile;

    /// <summary>Gets the experience an hour; null when never played.</summary>
    public double? Experience { get; set; }

    /// <summary>Gets the jobs' experience an hour; null when never played.</summary>
    public double? Jobs { get; set; }

    /// <summary>Gets or sets the share of the time spent walking; <see langword="null"/> when no session says it.</summary>
    public double? Travel { get; set; }

    /// <summary>Gets or sets the share of the fights lost; <see langword="null"/> with no fight.</summary>
    public double? Losses { get; set; }

    /// <summary>Gets the items an hour.</summary>
    public IReadOnlyDictionary<int, double> Items { get; set; } = new Dictionary<int, double>();

    /// <summary>Gets the monsters' achievements left to finish there; null when the character's are not known.</summary>
    public int? Achievements { get; init; }

    /// <summary>Gets how many archmonsters live there.</summary>
    public int Archmonsters { get; init; }

    /// <summary>Gets or sets what the place gives of what is wanted, under its kamas.</summary>
    [ObservableProperty]
    public partial string Given { get; set; } = "";

    /// <summary>Gets the rest of its figures, shown once asked for.</summary>
    public IReadOnlyList<ZoneFigure> Figures { get; set; } = [];

    /// <summary>Gets or sets a value indicating whether the rest of its figures shows.</summary>
    [ObservableProperty]
    public partial bool IsOpen { get; set; }

    /// <summary>Gets whether it comes from runs played there, rather than reckoned.</summary>
    public bool IsMeasured { get; set; }

    /// <summary>Gets the word that says so.</summary>
    public string Basis { get; set; } = "";

    /// <summary>Gets what it is reckoned or measured on.</summary>
    public string Detail { get; init; } = "";

    /// <summary>Gets the fights' kamas and the items' value an hour, apart, of the runs played there (D697).</summary>
    public string Split { get; set; } = "";

    /// <summary>Gets the items that bring the most.</summary>
    public IReadOnlyList<FarmLootViewModel> Best { get; init; } = [];

    /// <summary>Gets whether the sub-area opens a few weeks a year only.</summary>
    public bool IsSeasonal { get; init; }

    /// <summary>Initializes a new instance of the <see cref="FarmZoneViewModel"/> class.</summary>
    /// <param name="make">Makes a profile for it.</param>
    public FarmZoneViewModel(Action<FarmZoneViewModel> make)
    {
        _make = make;
    }

    [RelayCommand]
    private void Open()
    {
        IsOpen = !IsOpen;
    }

    [RelayCommand]
    private void Make()
    {
        _make(this);
    }
}
