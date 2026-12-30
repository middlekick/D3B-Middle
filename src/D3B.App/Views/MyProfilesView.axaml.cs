using Avalonia.Controls;
using Avalonia.Interactivity;

namespace D3B.App.Views;

/// <summary>The player's profiles, a card each, to start, to change and to sort (D688).</summary>
internal sealed partial class MyProfilesView : UserControl
{
    /// <summary>Initializes a new instance of the <see cref="MyProfilesView"/> class.</summary>
    public MyProfilesView()
    {
        InitializeComponent();
    }

    private void OnMenuRowClick(object? sender, RoutedEventArgs e)
    {
        FlyoutRows.Close(sender);
    }
}
