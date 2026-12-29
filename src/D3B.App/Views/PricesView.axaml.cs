using Avalonia.Controls;
using Avalonia.Interactivity;

namespace D3B.App.Views;

/// <summary>What the items sell for and where they come from, and what an hour of fights brings by sub-area (D655).</summary>
internal sealed partial class PricesView : UserControl
{
    /// <summary>Initializes a new instance of the <see cref="PricesView"/> class.</summary>
    public PricesView()
    {
        InitializeComponent();
    }

    private void OnMenuRowClick(object? sender, RoutedEventArgs e)
    {
        FlyoutRows.Close(sender);
    }
}
