using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.App.Localization;
using D3B.App.Updates;
using D3B.App.ViewModels.AppSettings;
using D3B.App.ViewModels.Bottom;
using D3B.Bot.Prices;
using D3B.Data;
using D3B.Storage;
using D3B.Storage.Accounts;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.App.ViewModels.Home;

/// <summary>Whether D3B is ready: one line when all is well, else what to look at (D761).</summary>
internal sealed partial class DiagnosisViewModel : ObservableObject
{
    // The daily backup is made while D3B runs: two days without one is a failure, or D3B left closed.
    private static readonly TimeSpan _oldBackup = TimeSpan.FromDays(2);

    // The game changes its average prices each day.
    private const int OldPrices = 3;

    private readonly Localizer _localizer;
    private readonly ProfilesViewModel _profiles;
    private readonly BackupsViewModel _backups;
    private readonly ProblemsViewModel _problems;
    private readonly UpdatesViewModel _updates;
    private readonly string _folder;

    /// <summary>Gets what was looked at, the problems first.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<DiagnosisLineViewModel> Lines { get; private set; } = [];

    /// <summary>Gets the whole in a line.</summary>
    [ObservableProperty]
    public partial string Summary { get; private set; } = "";

    /// <summary>Gets whether all is well.</summary>
    [ObservableProperty]
    public partial bool IsWell { get; private set; }

    /// <summary>Gets whether the host runs, so that something can be told.</summary>
    [ObservableProperty]
    public partial bool IsShown { get; private set; }

    /// <summary>Gets whether the lines show.</summary>
    [ObservableProperty]
    public partial bool IsUnfolded { get; private set; }

    /// <summary>Initializes a new instance of the <see cref="DiagnosisViewModel"/> class.</summary>
    /// <param name="localizer">The app's texts.</param>
    /// <param name="profiles">The profiles.</param>
    /// <param name="backups">The backups.</param>
    /// <param name="problems">The problems the bottom panel lists.</param>
    /// <param name="updates">The app's version.</param>
    /// <param name="folder">The app's folder, or <see langword="null"/> for the one it runs from.</param>
    public DiagnosisViewModel(Localizer localizer, ProfilesViewModel profiles, BackupsViewModel backups, ProblemsViewModel problems, UpdatesViewModel updates, string? folder = null)
    {
        _localizer = localizer;
        _profiles = profiles;
        _backups = backups;
        _problems = problems;
        _updates = updates;
        _folder = folder ?? AppContext.BaseDirectory;
    }

    /// <summary>Finds the database the launcher gives when the one in use is D3B's own: the app was then started without it.</summary>
    /// <param name="folder">The app's folder.</param>
    /// <param name="database">The database in use.</param>
    /// <returns>The launcher's, or <see langword="null"/>.</returns>
    internal static string? LaunchersDatabase(string folder, string database)
    {
        if (Directory.GetParent(Path.TrimEndingDirectorySeparator(folder)) is not { Exists: true } parent || !string.Equals(database, StorageSettings.DefaultPath, StringComparison.OrdinalIgnoreCase))
            return null;

        // The folder's name has an accent, which an unzipping may have lost: the launcher looks for it the same way.
        return parent.EnumerateDirectories("D3B Test donn*").Select(data => Path.Combine(data.FullName, "d3b.db")).FirstOrDefault(File.Exists);
    }

    /// <summary>Looks again.</summary>
    /// <param name="services">The host's services, once it runs.</param>
    public void Refresh(IServiceProvider? services)
    {
        IsShown = services is not null;

        if (services is null)
            return;

        var time = services.GetService<TimeProvider>() ?? TimeProvider.System;
        var found = Look(services, time).OrderByDescending(line => line.IsProblem).ToList();

        if (found.SequenceEqual(Lines))
            return;

        var problems = found.Count(line => line.IsProblem);

        Lines = found;
        IsWell = problems is 0;
        Summary = IsWell ? _localizer.Format("DiagnosisWell", ReleaseNotes.Current.Test) : _localizer.Plural("DiagnosisProblems", problems);
    }

    private IEnumerable<DiagnosisLineViewModel> Look(IServiceProvider services, TimeProvider time)
    {
        var culture = _localizer.Culture;
        var now = time.GetUtcNow();
        var build = services.GetService<ClientBuild>()?.Version;

        yield return Line("Version", _localizer.Format("DiagnosisVersion", ReleaseNotes.Current.Test, _updates.Version));

        if (build is not null)
            yield return Line("Game", _localizer.Format(build == _updates.ClientVersion ? "DiagnosisGame" : "DiagnosisOtherGame", build, _updates.ClientVersion));

        if (services.GetService<StorageSettings>() is { } storage)
        {
            var other = LaunchersDatabase(_folder, storage.Path);

            yield return Line("Data", other is not null ? _localizer.Format("DiagnosisNoLauncher", Path.GetDirectoryName(other)) : _localizer.Format("DiagnosisData", Path.GetDirectoryName(storage.Path), services.GetService<AccountBook>()?.Characters.Count ?? 0), other is not null);
        }

        var review = _profiles.Items.Count(profile => profile.NeedsReview);

        yield return Line("Profiles", review > 0 ? _localizer.Plural("DiagnosisReview", review) : _localizer.Format("DiagnosisProfiles", _profiles.Items.Count(profile => !profile.IsGiven)), review > 0);

        if (services.GetService<PriceBook>() is { } prices)
        {
            var old = prices.Day is { } day ? DateOnly.FromDateTime(time.GetLocalNow().Date).DayNumber - day.DayNumber : (int?)null;

            yield return Line("Prices", old is null ? _localizer["DiagnosisNoPrices"] : _localizer.Format(old > OldPrices ? "DiagnosisOldPrices" : "DiagnosisPrices", prices.Day!.Value.ToString("d", culture)));
        }

        if (_backups.IsAvailable)
        {
            var last = _backups.Items.Count > 0 ? _backups.Items[0].Backup.At : (DateTimeOffset?)null;

            yield return Line("Backup", _backups.Notices.Count > 0 ? string.Join(" ", _backups.Notices) : _backups.LastLine, _backups.Notices.Count > 0 || last is null || now - last > _oldBackup);
        }

        yield return Line("Problems", _problems.Errors + _problems.Warnings > 0 ? _localizer.Format("DiagnosisErrors", _problems.Errors, _problems.Warnings) : _localizer["DiagnosisNoError"], _problems.Errors > 0);
    }

    private DiagnosisLineViewModel Line(string key, string text, bool isProblem = false)
    {
        return new DiagnosisLineViewModel(_localizer["Diagnosis" + key + "Name"], text, isProblem);
    }

    [RelayCommand]
    private void Fold()
    {
        IsUnfolded = !IsUnfolded;
    }
}
