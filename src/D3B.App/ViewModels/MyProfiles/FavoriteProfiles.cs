using D3B.App.Hosting;

namespace D3B.App.ViewModels.MyProfiles;

/// <summary>The profiles marked with a star, which the profiles' page and the home page show first (D762).</summary>
internal sealed class FavoriteProfiles
{
    private readonly AppPreferences? _preferences;
    private readonly HashSet<string> _ids;

    /// <summary>Gets a number that changes each time a star does.</summary>
    public int Version { get; private set; }

    /// <summary>Initializes a new instance of the <see cref="FavoriteProfiles"/> class.</summary>
    /// <param name="preferences">What the app remembers, or <see langword="null"/> to remember nothing.</param>
    public FavoriteProfiles(AppPreferences? preferences)
    {
        _preferences = preferences;
        _ids = [.. preferences?.Favorites ?? []];
    }

    /// <summary>Tells whether a profile has a star.</summary>
    /// <param name="id">The profile's id.</param>
    /// <returns>Whether it has.</returns>
    public bool Contains(string id)
    {
        return _ids.Contains(id);
    }

    /// <summary>Gives a profile a star, or takes it back.</summary>
    /// <param name="id">The profile's id.</param>
    public void Toggle(string id)
    {
        if (!_ids.Remove(id))
            _ids.Add(id);

        Version++;
        _preferences?.RememberFavorites(_ids);
    }
}
