using Avalonia.Controls;
using Avalonia.Interactivity;

namespace D3B.App.Views;

/// <summary>What the characters of a server own, and where it is (D749).</summary>
internal sealed partial class WealthView : UserControl
{
    /// <summary>Initializes a new instance of the <see cref="WealthView"/> class.</summary>
    public WealthView()
    {
        InitializeComponent();
    }

    private void OnRuleAdded(object? sender, RoutedEventArgs e)
    {
        FlyoutRows.Close(sender);
    }
}
