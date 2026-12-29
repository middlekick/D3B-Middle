using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace D3B.App.ViewModels.Zones;

/// <summary>A resource the zone's sub-areas give, which a click shows on the world's map (D653).</summary>
internal sealed partial class ZoneResourceViewModel : ObservableObject
{
    private readonly Action<int> _toggle;

    /// <summary>Gets the resource, by item.</summary>
    public int Id { get; }

    /// <summary>Gets its name.</summary>
    public string Name { get; }

    /// <summary>Gets how many maps and elements of the sub-areas give it.</summary>
    public string Detail { get; }

    /// <summary>Gets its icon, or <see langword="null"/> when the pack holds none.</summary>
    public IImage? Icon { get; }

    /// <summary>Gets whether its maps are the ones shown.</summary>
    public bool IsChosen { get; }

    /// <summary>Initializes a new instance of the <see cref="ZoneResourceViewModel"/> class.</summary>
    /// <param name="id">The resource, by item.</param>
    /// <param name="name">Its name.</param>
    /// <param name="detail">How many maps and elements give it.</param>
    /// <param name="icon">Its icon.</param>
    /// <param name="isChosen">Whether its maps are the ones shown.</param>
    /// <param name="toggle">Shows its maps, or no longer.</param>
    public ZoneResourceViewModel(int id, string name, string detail, IImage? icon, bool isChosen, Action<int> toggle)
    {
        Id = id;
        Name = name;
        Detail = detail;
        Icon = icon;
        IsChosen = isChosen;
        _toggle = toggle;
    }

    [RelayCommand]
    private void Toggle()
    {
        _toggle(Id);
    }
}
