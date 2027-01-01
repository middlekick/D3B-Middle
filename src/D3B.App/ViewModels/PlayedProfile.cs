using D3B.Bot.Activities;
using D3B.Studio.Assets;

namespace D3B.App.ViewModels;

/// <summary>The activity a profile plays, made with its settings to ask it what it would do, and never started (D800).</summary>
internal sealed class PlayedProfile
{
    private readonly ProfilesViewModel _profiles;
    private (string? Profile, int Version, bool IsHosted, BotActivity? Activity, object? Settings) _made;

    /// <summary>Initializes a new instance of the <see cref="PlayedProfile"/> class.</summary>
    /// <param name="profiles">The profiles.</param>
    public PlayedProfile(ProfilesViewModel profiles)
    {
        _profiles = profiles;
    }

    /// <summary>Gives a profile's activity, made again once the library changes.</summary>
    /// <param name="profile">The profile's id, or null for none.</param>
    /// <param name="services">The host's services, once it runs.</param>
    /// <returns>The activity and its settings, each null for a profile that plays several, or none.</returns>
    public (BotActivity? Activity, object? Settings) Of(string? profile, IServiceProvider? services)
    {
        var version = _profiles.Assets?.Version ?? 0;

        if (_made.Profile == profile && _made.Version == version && _made.IsHosted == services is not null)
            return (_made.Activity, _made.Settings);

        var (definition, json) = profile is null ? default : _profiles.FormOf(_profiles.Assets?.Find<ProfileAsset>(profile));
        var settings = definition is null || json is null ? null : definition.Settings.Read(json).Settings;
        BotActivity? made = null;

        try
        {
            made = definition is null || services is null ? null : definition.Create(services, settings);
        }
        catch (Exception exception) when (exception is ActivityException or InvalidOperationException or ArgumentException)
        {
            // Settings that do not hold are said as it starts.
        }

        (_made.Activity as IDisposable)?.Dispose();
        _made = (profile, version, services is not null, made, settings);

        return (made, settings);
    }
}
