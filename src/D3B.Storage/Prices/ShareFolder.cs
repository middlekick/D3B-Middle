using D3B.Bot.Prices;

namespace D3B.Storage.Prices;

/// <summary>Keeps what others gave, a file each in a folder beside the database (D720).</summary>
/// <remarks>Each is read again as if just given: what is too old by now, or was changed, is left out.</remarks>
public sealed class ShareFolder
{
    /// <summary>The folder's name.</summary>
    internal const string Name = "shared";

    private const int MostName = 40;

    private readonly string _path;
    private readonly SharedBook _book;
    private readonly TimeProvider _time;

    /// <summary>Initializes a new instance of the <see cref="ShareFolder"/> class.</summary>
    /// <param name="settings">Where the database lives.</param>
    /// <param name="prices">The prices, whose others' part it fills.</param>
    /// <param name="time">The clock.</param>
    public ShareFolder(StorageSettings settings, PriceBook prices, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(prices);

        _path = Path.Combine(Path.GetDirectoryName(settings.Path)!, Name);
        _book = prices.Shared;
        _time = time;
    }

    /// <summary>Makes a file's name of a source's, which the player types.</summary>
    /// <param name="source">The name typed.</param>
    /// <returns>The name, only of what a file's may hold; empty when nothing of it is.</returns>
    public static string NameOf(string source)
    {
        ArgumentNullException.ThrowIfNull(source);

        var kept = string.Concat(source.Where(letter => char.IsLetterOrDigit(letter) || letter is ' ' or '-' or '_')).Trim();

        return kept.Length > MostName ? kept[..MostName].Trim() : kept;
    }

    /// <summary>Takes back what was kept.</summary>
    public void Load()
    {
        if (!Directory.Exists(_path))
            return;

        foreach (var file in Directory.EnumerateFiles(_path, "*.json"))
        {
            if (new FileInfo(file).Length <= ShareFile.MostBytes && ShareFile.Read(File.ReadAllBytes(file), _time.GetUtcNow()) is { } read)
                _book.Put(Path.GetFileNameWithoutExtension(file), read);
        }
    }

    /// <summary>Takes what someone gives, in place of what it gave before.</summary>
    /// <param name="source">Who, a <see cref="NameOf"/>.</param>
    /// <param name="bytes">The file it gave.</param>
    /// <returns>What it gives, or <see langword="null"/> when it is no such file: nothing changes then.</returns>
    public ShareFile? Put(string source, ReadOnlySpan<byte> bytes)
    {
        if (ShareFile.Read(bytes, _time.GetUtcNow()) is not { } read)
            return null;

        Directory.CreateDirectory(_path);
        File.WriteAllBytes(FileOf(source), read.Write());
        _book.Put(source, read);

        return read;
    }

    /// <summary>Forgets what someone gave.</summary>
    /// <param name="source">Who.</param>
    public void Remove(string source)
    {
        File.Delete(FileOf(source));
        _book.Remove(source);
    }

    private string FileOf(string source)
    {
        return Path.Combine(_path, NameOf(source) + ".json");
    }
}
