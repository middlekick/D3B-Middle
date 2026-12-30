using Avalonia.Controls;
using Avalonia.Interactivity;

namespace D3B.App.Views;

/// <summary>The archmonsters and the dungeons' guardians, what the character holds of their souls, and the runs that go for the others (D714).</summary>
internal sealed partial class ArchmonstersView : UserControl
{
    /// <summary>Initializes a new instance of the <see cref="ArchmonstersView"/> class.</summary>
    public ArchmonstersView()
    {
        InitializeComponent();
    }

    private void OnMenuRowClick(object? sender, RoutedEventArgs e)
    {
        FlyoutRows.Close(sender);
    }
}
