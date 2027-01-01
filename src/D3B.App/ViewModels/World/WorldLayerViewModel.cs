using CommunityToolkit.Mvvm.ComponentModel;

namespace D3B.App.ViewModels.World;

/// <summary>A layer of the map, as its menu ticks it.</summary>
internal sealed partial class WorldLayerViewModel : ObservableObject
{
    private readonly Action<WorldLayerViewModel> _changed;

    /// <summary>Gets what it shows.</summary>
    public WorldLayerKind Kind { get; }

    /// <summary>Gets or sets its name, in the language chosen.</summary>
    [ObservableProperty]
    public partial string Name { get; set; } = "";

    /// <summary>Gets or sets what it found, or why it shows nothing; empty while off.</summary>
    [ObservableProperty]
    public partial string Count { get; set; } = "";

    /// <summary>Gets or sets whether the map shows it.</summary>
    [ObservableProperty]
    public partial bool IsOn { get; set; }

    /// <summary>Gets or sets whether it can be ticked: not once the map shows as many as it can.</summary>
    [ObservableProperty]
    public partial bool CanChange { get; set; } = true;

    /// <summary>Initializes a new instance of the <see cref="WorldLayerViewModel"/> class.</summary>
    /// <param name="kind">What it shows.</param>
    /// <param name="changed">Told when it is ticked or not.</param>
    public WorldLayerViewModel(WorldLayerKind kind, Action<WorldLayerViewModel> changed)
    {
        Kind = kind;
        _changed = changed;
    }

    partial void OnIsOnChanged(bool value)
    {
        _changed(this);
    }
}
