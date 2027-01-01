using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.App.Hosting;

namespace D3B.App.ViewModels.Targets;

/// <summary>A set in the list (D829).</summary>
internal sealed partial class SetRowViewModel : ObservableObject
{
    private readonly Action<SetRowViewModel> _select;

    /// <summary>Gets the set.</summary>
    public SetChoice Choice { get; }

    /// <summary>Gets its name.</summary>
    public string Name => Choice.Name;

    /// <summary>Gets or sets how many of its results are had, and what the rest costs.</summary>
    [ObservableProperty]
    public partial string Standing { get; set; } = "";

    /// <summary>Gets or sets the share had, in hundredths.</summary>
    [ObservableProperty]
    public partial double Share { get; set; }

    /// <summary>Gets or sets whether nothing is left.</summary>
    [ObservableProperty]
    public partial bool IsReached { get; set; }

    /// <summary>Gets or sets whether it is the one shown.</summary>
    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    /// <summary>Initializes a new instance of the <see cref="SetRowViewModel"/> class.</summary>
    /// <param name="choice">The set.</param>
    /// <param name="select">Shows it.</param>
    public SetRowViewModel(SetChoice choice, Action<SetRowViewModel> select)
    {
        Choice = choice;
        _select = select;
    }

    [RelayCommand]
    private void Select()
    {
        _select(this);
    }
}
