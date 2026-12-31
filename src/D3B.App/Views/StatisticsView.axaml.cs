using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using D3B.App.Localization;
using D3B.App.ViewModels.Statistics;

namespace D3B.App.Views;

/// <summary>The statistics: what the runs D3B kept brought, by character and period (D146, D327).</summary>
internal sealed partial class StatisticsView : UserControl
{
    /// <summary>Initializes a new instance of the <see cref="StatisticsView"/> class.</summary>
    public StatisticsView()
    {
        InitializeComponent();
    }

    private void OnMenuRowClick(object? sender, RoutedEventArgs e)
    {
        FlyoutRows.Close(sender);
    }

    private async void OnExportClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not StatisticsViewModel model || TopLevel.GetTopLevel(this)?.StorageProvider is not { } storage)
            return;

        FlyoutRows.Close(sender);

        var (name, content) = model.Export();
        var file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            SuggestedFileName = name,
            DefaultExtension = ".csv",
            FileTypeChoices = [new FilePickerFileType("CSV") { Patterns = ["*.csv"] }],
        });

        if (file is null)
            return;

        try
        {
            using (file)
            {
                var stream = await file.OpenWriteAsync();

                await using (stream)
                    await stream.WriteAsync(content);
            }

            model.ExportText = Localizer.Instance.Format("StatisticsExported", file.Name);
        }

        // Open in Excel, a file cannot be written over.
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            model.ExportText = Localizer.Instance.Format("JournalNotSaved", exception.Message);
        }
    }
}
