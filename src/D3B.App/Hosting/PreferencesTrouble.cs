namespace D3B.App.Hosting;

/// <summary>What became of the app's settings as it started (D733).</summary>
internal enum PreferencesTrouble
{
    /// <summary>Nothing: they were read, or there were none yet.</summary>
    None,

    /// <summary>The file could not be read, and the one before it serves.</summary>
    Previous,

    /// <summary>Neither could be read: the app starts with its own.</summary>
    Lost,
}
