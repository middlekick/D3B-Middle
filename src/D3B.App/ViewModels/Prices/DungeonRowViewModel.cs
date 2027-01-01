using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace D3B.App.ViewModels.Prices;

/// <summary>A dungeon in the dungeons' list (D775, D776).</summary>
internal sealed partial class DungeonRowViewModel : ObservableObject
{
    /// <summary>Gets the dungeon.</summary>
    public required int Id { get; init; }

    /// <summary>Gets its name and level.</summary>
    public required string Name { get; init; }

    /// <summary>Gets what the tries say of its way.</summary>
    public required string Route { get; init; }

    /// <summary>Gets whether it was gone through without a detour.</summary>
    public bool IsSimple { get; init; }

    /// <summary>Gets whether its last try was stuck.</summary>
    public bool IsStuck { get; init; }

    /// <summary>Gets how its tries ended.</summary>
    public string Tries { get; init; } = "";

    /// <summary>Gets what they gave and cost.</summary>
    public string Balance { get; init; } = "";

    /// <summary>Gets what the captures became.</summary>
    public string Souls { get; init; } = "";

    /// <summary>Gets the net of a try, or that it is unknown.</summary>
    public string Net { get; init; } = "";

    /// <summary>Gets why the net is unknown.</summary>
    public string Missing { get; init; } = "";

    /// <summary>Gets whether the net is a gain.</summary>
    public bool IsGain { get; init; }

    /// <summary>Gets the last tries, the latest first.</summary>
    public IReadOnlyList<DungeonTryViewModel> Last { get; init; } = [];

    /// <summary>Gets or sets whether its last tries show.</summary>
    [ObservableProperty]
    public partial bool IsOpen { get; set; }

    [RelayCommand]
    private void Toggle()
    {
        IsOpen = !IsOpen;
    }
}
