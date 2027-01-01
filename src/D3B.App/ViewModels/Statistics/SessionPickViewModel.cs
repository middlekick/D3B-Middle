using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace D3B.App.ViewModels.Statistics;

/// <summary>Whether a session of the list is one of the two put side by side (D783).</summary>
internal sealed partial class SessionPickViewModel : ObservableObject
{
    private readonly Action<int> _toggled;

    /// <summary>Gets the session.</summary>
    public int RunId { get; }

    /// <summary>Gets or sets a value indicating whether it is one of them.</summary>
    [ObservableProperty]
    public partial bool IsOn { get; set; }

    /// <summary>Initializes a new instance of the <see cref="SessionPickViewModel"/> class.</summary>
    /// <param name="runId">The session.</param>
    /// <param name="toggled">Takes it, or leaves it.</param>
    public SessionPickViewModel(int runId, Action<int> toggled)
    {
        RunId = runId;
        _toggled = toggled;
    }

    [RelayCommand]
    private void Toggle()
    {
        _toggled(RunId);
    }
}
