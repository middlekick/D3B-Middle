using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.Data.Mounts;

namespace D3B.App.ViewModels.Breeding;

/// <summary>A mount of the list (D724).</summary>
internal sealed partial class BreedingRowViewModel : ObservableObject
{
    private readonly Action<BreedingRowViewModel> _select;

    /// <summary>Gets the mount.</summary>
    public Mount Mount { get; }

    /// <summary>Gets its name.</summary>
    public string Name { get; }

    /// <summary>Gets its picture.</summary>
    public IImage? Icon { get; init; }

    /// <summary>Gets its generation, in words.</summary>
    public string GenerationText { get; init; } = "";

    /// <summary>Gets or sets how many of it are owned, nothing for none.</summary>
    [ObservableProperty]
    public partial string Owned { get; set; } = "";

    /// <summary>Gets or sets whether it is the one wanted.</summary>
    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    /// <summary>Initializes a new instance of the <see cref="BreedingRowViewModel"/> class.</summary>
    /// <param name="mount">The mount.</param>
    /// <param name="name">Its name.</param>
    /// <param name="select">Makes it the one wanted.</param>
    public BreedingRowViewModel(Mount mount, string name, Action<BreedingRowViewModel> select)
    {
        Mount = mount;
        Name = name;
        _select = select;
    }

    [RelayCommand]
    private void Select()
    {
        _select(this);
    }
}
