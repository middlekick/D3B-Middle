using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace D3B.App.ViewModels.World;

/// <summary>What the zones' color can tell, as the map's menu offers it.</summary>
internal sealed partial class WorldShadeChoiceViewModel : ObservableObject
{
    private readonly Action<WorldShadeKind> _choose;

    /// <summary>Gets what it tells.</summary>
    public WorldShadeKind Kind { get; }

    /// <summary>Gets or sets its name, in the language chosen.</summary>
    [ObservableProperty]
    public partial string Name { get; set; } = "";

    /// <summary>Gets or sets whether it is the one chosen.</summary>
    [ObservableProperty]
    public partial bool IsOn { get; set; }

    /// <summary>Gets or sets whether it can be chosen.</summary>
    [ObservableProperty]
    public partial bool CanChoose { get; set; } = true;

    /// <summary>Initializes a new instance of the <see cref="WorldShadeChoiceViewModel"/> class.</summary>
    /// <param name="kind">What it tells.</param>
    /// <param name="choose">Chooses it.</param>
    public WorldShadeChoiceViewModel(WorldShadeKind kind, Action<WorldShadeKind> choose)
    {
        Kind = kind;
        _choose = choose;
    }

    [RelayCommand]
    private void Choose()
    {
        _choose(Kind);
    }
}
