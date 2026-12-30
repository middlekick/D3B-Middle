using CommunityToolkit.Mvvm.Input;

namespace D3B.App.ViewModels.Zones;

/// <summary>A sub-area found by its name, added whole to the zone by a press (D706).</summary>
internal sealed partial class ZoneSubAreaFoundViewModel
{
    private readonly Action<int> _add;

    /// <summary>Gets the sub-area's id.</summary>
    public int Id { get; }

    /// <summary>Gets its name in the game's language.</summary>
    public string Name { get; }

    /// <summary>Gets its level, its maps, its insides, and why no character walks there when none does.</summary>
    public string Detail { get; }

    /// <summary>Gets whether a character walks there from a zaap.</summary>
    public bool IsReached { get; }

    /// <summary>Initializes a new instance of the <see cref="ZoneSubAreaFoundViewModel"/> class.</summary>
    /// <param name="id">The sub-area's id.</param>
    /// <param name="name">Its name.</param>
    /// <param name="detail">What it is, said.</param>
    /// <param name="isReached">Whether a character walks there from a zaap.</param>
    /// <param name="add">What adding it does, given its id.</param>
    public ZoneSubAreaFoundViewModel(int id, string name, string detail, bool isReached, Action<int> add)
    {
        Id = id;
        Name = name;
        Detail = detail;
        IsReached = isReached;
        _add = add;
    }

    [RelayCommand]
    private void Add()
    {
        _add(Id);
    }
}
