using Avalonia.Controls;
using Avalonia.Interactivity;

namespace D3B.App.Views;

/// <summary>The mount wanted, its parents, what to do next and the runs that catch, craft and buy (D724).</summary>
internal sealed partial class BreedingView : UserControl
{
    /// <summary>Initializes a new instance of the <see cref="BreedingView"/> class.</summary>
    public BreedingView()
    {
        InitializeComponent();
    }

    private void OnMenuRowClick(object? sender, RoutedEventArgs e)
    {
        FlyoutRows.Close(sender);
    }
}
