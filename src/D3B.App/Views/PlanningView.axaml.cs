using Avalonia.Controls;
using Avalonia.Interactivity;

namespace D3B.App.Views;

/// <summary>The plannings on the day's line, the stop planned and the day's report (D792 to D797).</summary>
internal sealed partial class PlanningView : UserControl
{
    /// <summary>Initializes a new instance of the <see cref="PlanningView"/> class.</summary>
    public PlanningView()
    {
        InitializeComponent();
    }

    private void OnMenuRowClick(object? sender, RoutedEventArgs e)
    {
        FlyoutRows.Close(sender);
    }
}
