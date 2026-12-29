using Avalonia.Controls;
using Avalonia.Interactivity;

namespace D3B.App.Views;

/// <summary>The quests and the achievements, by zone and level, what the character finished marked and the ticked ones played (D647).</summary>
internal sealed partial class QuestsView : UserControl
{
    /// <summary>Initializes a new instance of the <see cref="QuestsView"/> class.</summary>
    public QuestsView()
    {
        InitializeComponent();
    }

    private void OnMenuRowClick(object? sender, RoutedEventArgs e)
    {
        FlyoutRows.Close(sender);
    }
}
