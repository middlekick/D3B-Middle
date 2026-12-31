using Avalonia;
using D3B.App.Hosting;
using D3B.App.Updates;
using D3B.Storage.Backups;
using D3B.Studio.Assets;
using Microsoft.Extensions.Configuration;
using Velopack;

namespace D3B.App;

/// <summary>Starts the bots' host, then the window; stops the host once the window is gone (D91).</summary>
internal static class Program
{
    /// <summary>Runs the app.</summary>
    /// <param name="args">The command-line arguments, read as the host's configuration, as <c>D3B.Host</c> reads them.</param>
    /// <returns>The app's exit code.</returns>
    [STAThread]
    public static int Main(string[] args)
    {
        // First of all: run by its installer, an update or its uninstaller, the app does what they ask and ends here (D171).
        VelopackApp.Build().Run();

        // A folder of its own to try a version in, and nothing written to the owner's (D772).
        var sandbox = Sandbox.FolderOf(args);
        var remembered = sandbox is null ? AppPreferences.DefaultPath : Sandbox.PreferencesOf(sandbox);

        if (sandbox is not null)
            args = Sandbox.Prepare(sandbox, args, StudioSettings.DefaultPath, TimeProvider.System.GetUtcNow());

        // Before the host: it starts with the settings the app changed (D151).
        var preferences = AppPreferences.Load(remembered);
        var configuration = Configuration(preferences, args);

        // Before anything is open: the backup the player chose takes the files' place, the app's settings among them (D732).
        var backups = new BackupStore(BackupPlaces.Read(configuration), TimeProvider.System);
        var restoration = backups.RestoreAsked();

        if (restoration is not null)
        {
            preferences = AppPreferences.Load(remembered);
            configuration = Configuration(preferences, args);
        }

        var updates = new AppUpdates(new VelopackUpdateClient(UpdateSettings.SourceIn(configuration)));
        var host = new HostRunner(args, Settings(preferences));

        host.Start();
        _ = updates.CheckAsync();

        try
        {
            return BuildAvaloniaApp(() => new App { Host = host, Preferences = preferences, Updates = updates, Backups = backups, Restoration = restoration, IsSandbox = sandbox is not null }).StartWithClassicDesktopLifetime(args);
        }
        finally
        {
            // Off the UI's thread, which no longer runs: the bots stop, and the clients get their configuration back (D35).
            Task.Run(host.StopAsync).GetAwaiter().GetResult();

            // Last: installing the version downloaded may end the process at once (D173).
            updates.Finish();
        }
    }

    private static Dictionary<string, string?> Settings(AppPreferences preferences)
    {
        return new Dictionary<string, string?>(preferences.Host, StringComparer.OrdinalIgnoreCase) { [BackupPlaces.PreferencesKey] = preferences.Path };
    }

    // As the host reads them: the environment and the command line win over the app's settings.
    private static IConfigurationRoot Configuration(AppPreferences preferences, string[] args)
    {
        return new ConfigurationBuilder().AddInMemoryCollection(Settings(preferences)).AddEnvironmentVariables().AddCommandLine(args).Build();
    }

    private static AppBuilder BuildAvaloniaApp(Func<App> app)
    {
        return App.Configure(AppBuilder.Configure(app))
            .UsePlatformDetect()
            .LogToTrace();
    }
}
