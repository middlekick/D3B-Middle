using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using D3B.App.Localization;
using D3B.App.ViewModels.AppSettings;

namespace D3B.App.Views;

/// <summary>The backups in the settings' tab (D732).</summary>
internal sealed partial class BackupsView : UserControl
{
    /// <summary>Initializes a new instance of the <see cref="BackupsView"/> class.</summary>
    public BackupsView()
    {
        InitializeComponent();
    }

    private async void OnChooseSecondFolderClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not BackupsViewModel backups || TopLevel.GetTopLevel(this)?.StorageProvider is not { } storage)
            return;

        var folders = await storage.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = Localizer.Instance["SettingSecondFolder"] });

        if (folders is [var folder, ..] && folder.TryGetLocalPath() is { } path)
            backups.UseSecondFolder(path);
    }
}
