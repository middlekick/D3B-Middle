namespace D3B.Network.Captures;

/// <summary>The captures the player keeps from the retention, in a folder of their own that it never sweeps (D734).</summary>
public static class KeptCaptures
{
    /// <summary>The folder, in the captures' one.</summary>
    public const string FolderName = "kept";

    /// <summary>Copies the captures written lately where they are never deleted; one kept already is copied again, as it may have grown.</summary>
    /// <param name="directory">The captures' folder.</param>
    /// <param name="since">The moment since which a capture is taken if something was written in it.</param>
    /// <returns>How many were copied.</returns>
    public static int Keep(string directory, DateTimeOffset since)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);

        if (!Directory.Exists(directory))
            return 0;

        var folder = Directory.CreateDirectory(Path.Combine(directory, FolderName)).FullName;
        var kept = 0;

        foreach (var file in new DirectoryInfo(directory).EnumerateFiles("*" + CaptureWriter.FileExtension).Where(file => file.LastWriteTimeUtc >= since.UtcDateTime))
        {
            // Shared with the relay, which may still write it; copied rather than moved for the same reason.
            using var source = new FileStream(file.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var target = File.Create(Path.Combine(folder, file.Name));

            source.CopyTo(target);
            kept++;
        }

        return kept;
    }
}
