using Avalonia.Controls;
using Avalonia.Interactivity;

namespace D3B.App.Views;

/// <summary>The smithmagic tab (D671).</summary>
internal sealed partial class SmithmagicView : UserControl
{
    /// <summary>Initializes a new instance of the <see cref="SmithmagicView"/> class.</summary>
    public SmithmagicView()
    {
        InitializeComponent();
    }

    private void OnMenuRowClick(object? sender, RoutedEventArgs e)
    {
        FlyoutRows.Close(sender);
    }
}
