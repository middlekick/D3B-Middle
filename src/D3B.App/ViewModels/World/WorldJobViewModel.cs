using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace D3B.App.ViewModels.World;

/// <summary>A gathering job, whose resources the world map may show (D691).</summary>
internal sealed partial class WorldJobViewModel : ObservableObject
{
    private readonly Action<WorldJobViewModel> _select;

    /// <summary>Gets the job's id.</summary>
    public int Id { get; }

    /// <summary>Gets its name.</summary>
    public string Name { get; }

    /// <summary>Gets its icon.</summary>
    public IImage? Icon { get; }

    /// <summary>Gets its resources, by level.</summary>
    public IReadOnlyList<WorldResourceViewModel> Resources { get; }

    /// <summary>Gets or sets whether its resources are listed.</summary>
    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    /// <summary>Initializes a new instance of the <see cref="WorldJobViewModel"/> class.</summary>
    /// <param name="id">The job's id.</param>
    /// <param name="name">Its name.</param>
    /// <param name="icon">Its icon.</param>
    /// <param name="resources">Its resources, by level.</param>
    /// <param name="select">Lists its resources.</param>
    public WorldJobViewModel(int id, string name, IImage? icon, IReadOnlyList<WorldResourceViewModel> resources, Action<WorldJobViewModel> select)
    {
        Id = id;
        Name = name;
        Icon = icon;
        Resources = resources;
        _select = select;
    }

    [RelayCommand]
    private void Select()
    {
        _select(this);
    }
}
