using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using D3B.App.ViewModels.Jobs;

namespace D3B.App.Views;

/// <summary>The professions, a craft's tree and strategies, the shopping list and what lies idle (D786 to D790).</summary>
internal sealed partial class JobsView : UserControl
{
    /// <summary>Initializes a new instance of the <see cref="JobsView"/> class.</summary>
    public JobsView()
    {
        InitializeComponent();
    }

    private void OnMenuRowClick(object? sender, RoutedEventArgs e)
    {
        FlyoutRows.Close(sender);
    }

    private async void OnCopyClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is JobsViewModel jobs && TopLevel.GetTopLevel(this)?.Clipboard is { } clipboard)
            await clipboard.SetTextAsync(jobs.ShoppingText);
    }
}
