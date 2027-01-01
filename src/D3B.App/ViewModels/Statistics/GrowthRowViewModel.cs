using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace D3B.App.ViewModels.Statistics;

/// <summary>A figure of a period beside that of the one before, which its chart draws once chosen (D784).</summary>
internal sealed partial class GrowthRowViewModel : ObservableObject
{
    private readonly Action<GrowthKind> _chosen;

    /// <summary>Gets what it follows.</summary>
    public GrowthKind Kind { get; }

    /// <summary>Gets its name.</summary>
    public string Name { get; init; } = "";

    /// <summary>Gets the period's figure.</summary>
    public string Now { get; init; } = "";

    /// <summary>Gets the figure of as many days before.</summary>
    public string Before { get; init; } = "";

    /// <summary>Gets how it moved.</summary>
    public string Change { get; init; } = "";

    /// <summary>Gets a value indicating whether it moved the right way: less spent is better.</summary>
    public bool IsBetter { get; init; }

    /// <summary>Gets a value indicating whether the chart draws it.</summary>
    [ObservableProperty]
    public partial bool IsOn { get; set; }

    /// <summary>Initializes a new instance of the <see cref="GrowthRowViewModel"/> class.</summary>
    /// <param name="kind">What it follows.</param>
    /// <param name="chosen">Draws it.</param>
    public GrowthRowViewModel(GrowthKind kind, Action<GrowthKind> chosen)
    {
        Kind = kind;
        _chosen = chosen;
    }

    [RelayCommand]
    private void Choose()
    {
        _chosen(Kind);
    }
}
