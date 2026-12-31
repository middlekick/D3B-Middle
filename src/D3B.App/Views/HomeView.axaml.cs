using Avalonia;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Threading;
using D3B.App.ViewModels;
using D3B.App.ViewModels.Home;

namespace D3B.App.Views;

/// <summary>The home page, the editor's first tab: the characters' cards, what to make, the assets changed last, and where the host stands while it does not run (D320, D406, D514).</summary>
internal sealed partial class HomeView : UserControl
{
    private HomeLauncherViewModel? _launcher;

    /// <summary>Initializes a new instance of the <see cref="HomeView"/> class.</summary>
    public HomeView()
    {
        InitializeComponent();
    }

    /// <inheritdoc/>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _launcher = (DataContext as MainViewModel)?.Home.Launcher;

        if (_launcher is { } launcher)
            launcher.Prepared += ShowLauncher;
    }

    /// <inheritdoc/>
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);

        if (_launcher is { } launcher)
            launcher.Prepared -= ShowLauncher;
    }

    // Once laid out: the panel was hidden until then.
    private void ShowLauncher()
    {
        Dispatcher.UIThread.Post(() => LaunchPanel.BringIntoView(), DispatcherPriority.Background);
    }

    private async void OnCopyFailureClick(object? sender, RoutedEventArgs e)
    {
        // What to run to fix it, often: a command the owner pastes in a terminal.
        if (DataContext is MainViewModel { HostFailure: { } failure } && TopLevel.GetTopLevel(this)?.Clipboard is { } clipboard)
            await clipboard.SetTextAsync(failure);
    }
}
