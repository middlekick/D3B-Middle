using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using D3B.App.ViewModels.Quests;

namespace D3B.App.Views;

/// <summary>The quests and the achievements, by zone and level, what the character finished marked and the ticked ones played (D647).</summary>
internal sealed partial class QuestsView : UserControl
{
    /// <summary>Initializes a new instance of the <see cref="QuestsView"/> class.</summary>
    public QuestsView()
    {
        InitializeComponent();
    }

    private async void OnGuideClick(object? sender, RoutedEventArgs e)
    {
        if ((DataContext as QuestsViewModel)?.Run.Guide is { } page && TopLevel.GetTopLevel(this)?.Launcher is { } launcher)
            await launcher.LaunchUriAsync(page);
    }

    private async void OnCopyNeedsClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is QuestsViewModel { NeedsList: { Length: > 0 } list } && TopLevel.GetTopLevel(this)?.Clipboard is { } clipboard)
            await clipboard.SetTextAsync(list);
    }

    private void OnMenuRowClick(object? sender, RoutedEventArgs e)
    {
        FlyoutRows.Close(sender);
    }
}
