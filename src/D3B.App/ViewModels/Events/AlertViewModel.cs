using CommunityToolkit.Mvvm.ComponentModel;
using D3B.Storage.Events;

namespace D3B.App.ViewModels.Events;

/// <summary>Whether a kind of event shows a toast (D760).</summary>
internal sealed partial class AlertViewModel : ObservableObject
{
    private readonly Action _changed;

    /// <summary>Gets the kind.</summary>
    public EventKind Kind { get; }

    /// <summary>Gets its name.</summary>
    [ObservableProperty]
    public partial string Name { get; set; } = "";

    /// <summary>Gets or sets whether a toast says it.</summary>
    [ObservableProperty]
    public partial bool IsOn { get; set; }

    /// <summary>Initializes a new instance of the <see cref="AlertViewModel"/> class.</summary>
    /// <param name="kind">The kind.</param>
    /// <param name="isOn">Whether a toast says it.</param>
    /// <param name="changed">Called once the owner changes it.</param>
    public AlertViewModel(EventKind kind, bool isOn, Action changed)
    {
        Kind = kind;
        IsOn = isOn;
        _changed = changed;
    }

    partial void OnIsOnChanged(bool value)
    {
        _changed?.Invoke();
    }
}
