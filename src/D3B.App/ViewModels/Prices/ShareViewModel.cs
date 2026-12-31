using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.App.Localization;
using D3B.Bot.Prices;
using D3B.Bot.Smithmagic;
using D3B.Storage.Prices;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.App.ViewModels.Prices;

/// <summary>Gives the prices read in the auction houses to another player in a file, and takes what others gave (D720).</summary>
/// <remarks>Nothing leaves or enters by itself: each is a click and a file the player chooses.</remarks>
internal sealed partial class ShareViewModel : ObservableObject
{
    private PriceBook? _prices;
    private CrushBook? _crushes;
    private ShareFolder? _folder;
    private TimeProvider _time = TimeProvider.System;
    private (object Sources, CultureInfo Culture)? _shown;

    /// <summary>Gets the app's texts.</summary>
    public Localizer Localizer { get; }

    /// <summary>Gets or sets what asks where to write a file of a name.</summary>
    public Func<string, Task<string?>>? PickExport { get; set; }

    /// <summary>Gets or sets what asks which files to read.</summary>
    public Func<Task<IReadOnlyList<string>>>? PickImport { get; set; }

    /// <summary>Gets or sets who the next file comes from; empty for the file's own name.</summary>
    [ObservableProperty]
    public partial string From { get; set; } = "";

    /// <summary>Gets what the last click did.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMessage))]
    public partial string Message { get; private set; } = "";

    /// <summary>Gets who gave something.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSources))]
    public partial IReadOnlyList<ShareSourceViewModel> Sources { get; private set; } = [];

    /// <summary>Gets whether there is something to say.</summary>
    public bool HasMessage => Message.Length > 0;

    /// <summary>Gets whether anyone gave something.</summary>
    public bool HasSources => Sources.Count > 0;

    /// <summary>Initializes a new instance of the <see cref="ShareViewModel"/> class.</summary>
    /// <param name="localizer">The app's texts.</param>
    public ShareViewModel(Localizer localizer)
    {
        Localizer = localizer;
    }

    /// <summary>Reads who gave something, once that or the language changed.</summary>
    /// <param name="services">The host's services, once it runs.</param>
    public void Refresh(IServiceProvider? services)
    {
        if (services is not null && _prices is null)
        {
            _prices = services.GetService<PriceBook>();
            _crushes = services.GetService<CrushBook>();
            _folder = services.GetService<ShareFolder>();
            _time = services.GetService<TimeProvider>() ?? TimeProvider.System;
        }

        if (_prices is null || (_shown is { } before && before.Equals((_prices.Shared.Sources, Localizer.Culture))))
            return;

        _shown = (_prices.Shared.Sources, Localizer.Culture);
        Sources =
        [
            .. _prices.Shared.Sources.Select(source => new ShareSourceViewModel(
                source.Key,
                Said(source.Value) + (source.Value.Prices.Select(entry => entry.Date).Concat(source.Value.Crushes.Select(entry => entry.Date)).DefaultIfEmpty().Max() is var last && last != default ? " · " + Ago.Of(Localizer, "Ago", last, _time.GetUtcNow()) : ""),
                new RelayCommand(() => Remove(source.Key)))),
        ];
    }

    [RelayCommand]
    private async Task ExportAsync()
    {
        if (_prices is null || _crushes is null || PickExport is null)
            return;

        var file = ShareFile.Of(_prices, _crushes, _time.GetUtcNow());

        if (file.Prices.Count is 0 && file.Crushes.Count is 0)
        {
            Message = Localizer["ShareNothing"];

            return;
        }

        if (await PickExport(Localizer["ShareFileName"] + ".json").ConfigureAwait(true) is not { } path)
            return;

        try
        {
            await File.WriteAllBytesAsync(path, file.Write()).ConfigureAwait(true);
            Message = Localizer.Format("ShareGiven", Said(file));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Message = exception.Message;
        }
    }

    [RelayCommand]
    private async Task ImportAsync()
    {
        if (_folder is null || PickImport is null || await PickImport().ConfigureAwait(true) is not { Count: > 0 } paths)
            return;

        var messages = new List<string>();

        foreach (var path in paths)
        {
            // One name for one file: several take their own.
            var typed = paths.Count is 1 ? ShareFolder.NameOf(From) : "";
            var name = typed.Length > 0 ? typed : ShareFolder.NameOf(Path.GetFileNameWithoutExtension(path));

            if (name.Length is 0)
                name = "?";

            try
            {
                messages.Add(new FileInfo(path).Length <= ShareFile.MostBytes && _folder.Put(name, await File.ReadAllBytesAsync(path).ConfigureAwait(true)) is { } read
                    ? Localizer.Format("ShareTaken", name, Said(read))
                    : Localizer.Format("ShareRefused", Path.GetFileName(path)));
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                messages.Add(exception.Message);
            }
        }

        From = "";
        Message = string.Join(Environment.NewLine, messages);
        Refresh(null);
    }

    private void Remove(string source)
    {
        try
        {
            _folder?.Remove(source);
            Message = "";
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Message = exception.Message;
        }

        Refresh(null);
    }

    private string Said(ShareFile file)
    {
        var prices = Localizer.Plural("SharePrices", file.Prices.DistinctBy(entry => (entry.Server, entry.Item)).Count());

        return file.Crushes.Count > 0 ? prices + " · " + Localizer.Plural("ShareCrushes", file.Crushes.Count) : prices;
    }
}
