using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace D3B.App.ViewModels.Jobs;

/// <summary>An item that can be crafted, in the list (D787).</summary>
internal sealed partial class RecipeRowViewModel : ObservableObject
{
    private readonly Action<int> _select;

    /// <summary>Gets the item.</summary>
    public int ItemId { get; }

    /// <summary>Gets its picture.</summary>
    public IImage? Icon { get; }

    /// <summary>Gets its name.</summary>
    public string Name { get; }

    /// <summary>Gets its profession and its level.</summary>
    public string Detail { get; }

    /// <summary>Gets what selling one leaves once its ingredients are paid.</summary>
    public string Gain { get; }

    /// <summary>Gets whether that is a gain.</summary>
    public bool IsGain { get; }

    /// <summary>Gets or sets whether its craft shows.</summary>
    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    /// <summary>Initializes a new instance of the <see cref="RecipeRowViewModel"/> class.</summary>
    /// <param name="itemId">The item.</param>
    /// <param name="icon">Its picture.</param>
    /// <param name="name">Its name.</param>
    /// <param name="detail">Its profession and its level.</param>
    /// <param name="gain">What selling one leaves.</param>
    /// <param name="isGain">Whether that is a gain.</param>
    /// <param name="select">Shows its craft.</param>
    public RecipeRowViewModel(int itemId, IImage? icon, string name, string detail, string gain, bool isGain, Action<int> select)
    {
        ItemId = itemId;
        Icon = icon;
        Name = name;
        Detail = detail;
        Gain = gain;
        IsGain = isGain;
        _select = select;
    }

    [RelayCommand]
    private void Select()
    {
        _select(ItemId);
    }
}
