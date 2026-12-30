using CommunityToolkit.Mvvm.Input;

namespace D3B.App.ViewModels.Prices;

/// <summary>A sub-area or a dungeon of the prices' tab, by what an hour of fights brings there (D655, D685).</summary>
internal sealed partial class FarmZoneViewModel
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
    public double Share { get; set; }

    /// <summary>Gets whether it comes from runs played there, rather than reckoned.</summary>
    public bool IsMeasured { get; init; }

    /// <summary>Gets the word that says so.</summary>
    public string Basis { get; init; } = "";

    /// <summary>Gets what it is reckoned or measured on.</summary>
    public string Detail { get; init; } = "";

    /// <summary>Gets the fights' kamas and the items' value an hour, apart, of the runs played there (D697).</summary>
    public string Split { get; init; } = "";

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
    private void Make()
    {
        _make(this);
    }
}
