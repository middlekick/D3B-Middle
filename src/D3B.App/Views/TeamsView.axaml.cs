using Avalonia.Controls;
using Avalonia.Interactivity;

namespace D3B.App.Views;

/// <summary>The teams, how each member stands and what each composition brings (D799 to D802).</summary>
internal sealed partial class TeamsView : UserControl
{
    /// <summary>Initializes a new instance of the <see cref="TeamsView"/> class.</summary>
    public TeamsView()
    {
        InitializeComponent();
    }

    private void OnMenuRowClick(object? sender, RoutedEventArgs e)
    {
        FlyoutRows.Close(sender);
    }
}
