using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;

namespace D3B.App.ViewModels.World;

/// <summary>A resource the world map may show, a tick of the resources' menu (D691).</summary>
internal sealed partial class WorldResourceViewModel : ObservableObject
{
    private readonly Action _changed;

    /// <summary>Gets the item gathered.</summary>
    public int ItemId { get; }

    /// <summary>Gets its name.</summary>
    public string Name { get; }

    /// <summary>Gets its icon.</summary>
    public IImage? Icon { get; }

    /// <summary>Gets the job's level it asks for.</summary>
    public int Level { get; }

    /// <summary>Gets how many squares of the world shown hold it, or that none is known.</summary>
    [ObservableProperty]
    public partial string Count { get; set; } = "";

    /// <summary>Gets or sets whether the map shows it.</summary>
    [ObservableProperty]
    public partial bool IsOn { get; set; }

    /// <summary>Initializes a new instance of the <see cref="WorldResourceViewModel"/> class.</summary>
    /// <param name="itemId">The item gathered.</param>
    /// <param name="name">Its name.</param>
    /// <param name="icon">Its icon.</param>
    /// <param name="level">The job's level it asks for.</param>
    /// <param name="changed">Called when the tick changes.</param>
    public WorldResourceViewModel(int itemId, string name, IImage? icon, int level, Action changed)
    {
        ItemId = itemId;
        Name = name;
        Icon = icon;
        Level = level;
        _changed = changed;
    }

    partial void OnIsOnChanged(bool value)
    {
        _changed();
    }
}
