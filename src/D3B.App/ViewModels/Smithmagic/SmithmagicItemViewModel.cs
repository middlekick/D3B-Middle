using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.Bot.Characters;

namespace D3B.App.ViewModels.Smithmagic;

/// <summary>An equipment the character carries, a row of the smithmagic tab (D671).</summary>
internal sealed partial class SmithmagicItemViewModel : ObservableObject
{
    private readonly Action<SmithmagicItemViewModel> _select;

    /// <summary>Gets the item.</summary>
    public InventoryItem Item { get; }

    /// <summary>Gets its icon, or <see langword="null"/> when the pack holds none.</summary>
    public IImage? Icon { get; }

    /// <summary>Gets its name.</summary>
    public string Name { get; }

    /// <summary>Gets its level and the job that works it.</summary>
    public string Detail { get; }

    /// <summary>Gets how good its lines are.</summary>
    public string Quality { get; }

    /// <summary>Gets how good its lines are, from 0 to 100.</summary>
    public double Share { get; }

    /// <summary>Gets whether the tab shows its lines.</summary>
    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    /// <summary>Initializes a new instance of the <see cref="SmithmagicItemViewModel"/> class.</summary>
    /// <param name="item">The item.</param>
    /// <param name="icon">Its icon.</param>
    /// <param name="name">Its name.</param>
    /// <param name="detail">Its level and the job that works it.</param>
    /// <param name="quality">How good its lines are.</param>
    /// <param name="share">How good its lines are, from 0 to 100.</param>
    /// <param name="select">Shows its lines.</param>
    public SmithmagicItemViewModel(InventoryItem item, IImage? icon, string name, string detail, string quality, double share, Action<SmithmagicItemViewModel> select)
    {
        Item = item;
        Icon = icon;
        Name = name;
        Detail = detail;
        Quality = quality;
        Share = share;
        _select = select;
    }

    [RelayCommand]
    private void Select()
    {
        _select(this);
    }
}
