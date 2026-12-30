using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.Bot.Smithmagic;

namespace D3B.App.ViewModels.Smithmagic;

/// <summary>An item to crush, with the coefficient from which it pays (D690).</summary>
internal sealed partial class CrushItemViewModel : ObservableObject
{
    private readonly Action<CrushItemViewModel> _select;

    /// <summary>Gets the item's id.</summary>
    public int ItemId { get; }

    /// <summary>Gets what crushing it gives.</summary>
    public CrushEstimate Estimate { get; }

    /// <summary>Gets what it costs.</summary>
    public long Cost { get; }

    /// <summary>Gets its icon.</summary>
    public IImage? Icon { get; }

    /// <summary>Gets its name.</summary>
    public string Name { get; }

    /// <summary>Gets its type, its level and what it costs.</summary>
    public string Detail { get; }

    /// <summary>Gets the coefficient from which it pays, said.</summary>
    public string BreakEven { get; }

    /// <summary>Gets what it brings at a coefficient of 100 %.</summary>
    public string Gain { get; }

    /// <summary>Gets whether it pays at 100 %.</summary>
    public bool IsPaying => Estimate.Worth > Cost;

    /// <summary>Gets or sets whether its runes show.</summary>
    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    /// <summary>Initializes a new instance of the <see cref="CrushItemViewModel"/> class.</summary>
    /// <param name="itemId">The item's id.</param>
    /// <param name="estimate">What crushing it gives.</param>
    /// <param name="cost">What it costs.</param>
    /// <param name="icon">Its icon.</param>
    /// <param name="name">Its name.</param>
    /// <param name="detail">Its type, its level and what it costs.</param>
    /// <param name="breakEven">The coefficient from which it pays, said.</param>
    /// <param name="gain">What it brings at 100 %, said.</param>
    /// <param name="select">Shows its runes.</param>
    public CrushItemViewModel(int itemId, CrushEstimate estimate, long cost, IImage? icon, string name, string detail, string breakEven, string gain, Action<CrushItemViewModel> select)
    {
        ItemId = itemId;
        Estimate = estimate;
        Cost = cost;
        Icon = icon;
        Name = name;
        Detail = detail;
        BreakEven = breakEven;
        Gain = gain;
        _select = select;
    }

    [RelayCommand]
    private void Select()
    {
        _select(this);
    }
}
