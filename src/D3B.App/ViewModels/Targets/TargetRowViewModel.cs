using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.App.Hosting;

namespace D3B.App.ViewModels.Targets;

/// <summary>A result asked for, in the list (D824).</summary>
internal sealed partial class TargetRowViewModel : ObservableObject
{
    private readonly Action<TargetRowViewModel> _show;

    /// <summary>Gets the result as it is kept.</summary>
    public TargetChoice Choice { get; }

    /// <summary>Gets its name.</summary>
    public string Name => Choice.Name;

    /// <summary>Gets how far it is.</summary>
    [ObservableProperty]
    public partial string Standing { get; set; } = "";

    /// <summary>Gets how far it is, in percent.</summary>
    [ObservableProperty]
    public partial double Share { get; set; }

    /// <summary>Gets whether it is reached.</summary>
    [ObservableProperty]
    public partial bool IsReached { get; set; }

    /// <summary>Gets whether it is the one shown.</summary>
    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    /// <summary>Initializes a new instance of the <see cref="TargetRowViewModel"/> class.</summary>
    /// <param name="choice">The result.</param>
    /// <param name="show">Shows it.</param>
    public TargetRowViewModel(TargetChoice choice, Action<TargetRowViewModel> show)
    {
        Choice = choice;
        _show = show;
    }

    [RelayCommand]
    private void Select()
    {
        _show(this);
    }
}
