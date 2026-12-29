using CommunityToolkit.Mvvm.Input;

namespace D3B.App.ViewModels.Prices;

/// <summary>A sub-area of the prices' tab, by what an hour of fights brings there (D655).</summary>
internal sealed partial class FarmZoneViewModel
{
    private readonly Action<FarmZoneViewModel> _make;

    /// <summary>Gets the sub-area.</summary>
    public int Id { get; }

    /// <summary>Gets its name.</summary>
    public string Name { get; }

    /// <summary>Gets the kamas an hour, by which the rows are ordered.</summary>
    public double PerHour { get; }

    /// <summary>Gets <see cref="PerHour"/>, as written.</summary>
    public string PerHourText { get; }

    /// <summary>Gets whether it comes from runs played there, rather than reckoned.</summary>
    public bool IsMeasured { get; }

    /// <summary>Gets the word that says so.</summary>
    public string Basis { get; }

    /// <summary>Gets what it is reckoned or measured on, and the items that bring the most.</summary>
    public string Detail { get; }

    /// <summary>Gets whether the sub-area opens a few weeks a year only.</summary>
    public bool IsSeasonal { get; }

    /// <summary>Initializes a new instance of the <see cref="FarmZoneViewModel"/> class.</summary>
    /// <param name="id">The sub-area.</param>
    /// <param name="name">Its name.</param>
    /// <param name="perHour">The kamas an hour.</param>
    /// <param name="perHourText">The kamas an hour, as written.</param>
    /// <param name="isMeasured">Whether it comes from runs played there.</param>
    /// <param name="basis">The word that says so.</param>
    /// <param name="detail">What it is reckoned or measured on.</param>
    /// <param name="isSeasonal">Whether the sub-area opens a few weeks a year only.</param>
    /// <param name="make">Makes a fight profile for it.</param>
    public FarmZoneViewModel(int id, string name, double perHour, string perHourText, bool isMeasured, string basis, string detail, bool isSeasonal, Action<FarmZoneViewModel> make)
    {
        Id = id;
        Name = name;
        PerHour = perHour;
        PerHourText = perHourText;
        IsMeasured = isMeasured;
        Basis = basis;
        Detail = detail;
        IsSeasonal = isSeasonal;
        _make = make;
    }

    [RelayCommand]
    private void Make()
    {
        _make(this);
    }
}
