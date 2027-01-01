using System.Globalization;
using System.IO.Compression;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace D3B.Studio.Assets;

/// <content>The versions an asset went through, and several assets in one file (D821, D822).</content>
public sealed partial class AssetLibrary
{
    /// <summary>The extension of a file that holds several assets.</summary>
    public const string BundleExtension = ".d3b.zip";

    private const int MostVersions = 20;
    private const int MostEntries = 2_000;
    private const long MostEntryBytes = 4 * 1024 * 1024;
    private const string VersionFormat = "yyyyMMdd-HHmmssfff";

    // Beside the project, which reads every file it holds.
    private string VersionsFolder => Folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + "-versions";

    /// <summary>Gets what an asset was before each time it was saved, the last first.</summary>
    /// <param name="id">The asset's id.</param>
    /// <returns>Its versions, none for one never saved twice.</returns>
    public IReadOnlyList<AssetVersion> VersionsOf(string id)
    {
        var folder = Path.Combine(VersionsFolder, SafeName(id));

        return !Directory.Exists(folder) ? [] : [.. Directory.EnumerateFiles(folder, "*.json")
            .Select(file => DateTime.TryParseExact(Path.GetFileNameWithoutExtension(file), VersionFormat, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var at) ? new AssetVersion(at, file) : null)
            .OfType<AssetVersion>()
            .OrderByDescending(version => version.At)];
    }

    /// <summary>Gives an asset back what it was, under the name and in the folder it has now: what it is becomes a version in turn.</summary>
    /// <param name="id">The asset's id.</param>
    /// <param name="version">What it was.</param>
    /// <param name="cancellationToken">Stops the writing.</param>
    /// <returns>The asset as saved.</returns>
    /// <exception cref="InvalidOperationException">The asset is not the project's.</exception>
    /// <exception cref="AssetFormatException">The version does not read.</exception>
    public async Task<Asset> RestoreAsync(string id, AssetVersion version, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(version);

        if (Find(id) is not { Path: { } path } asset)
            throw new InvalidOperationException($"The asset {id} is no asset of the project.");

        var was = AssetFiles.Read(await File.ReadAllTextAsync(version.File, cancellationToken).ConfigureAwait(false), asset.Name, path, asset.Kind);

        return await SaveAsync(was with { Id = id, Name = asset.Name, Path = path }, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Writes assets, and those of the project they use, in one file.</summary>
    /// <param name="ids">The assets' ids.</param>
    /// <param name="file">The file.</param>
    /// <param name="hidden">The characters' names, which no asset given away tells.</param>
    /// <param name="cancellationToken">Stops the writing.</param>
    /// <returns>How many assets the file holds.</returns>
    public async Task<int> ExportAsync(IReadOnlyCollection<string> ids, string file, IReadOnlyCollection<string> hidden, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(ids);
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(hidden);

        var held = new Dictionary<string, Asset>(StringComparer.Ordinal);
        var left = new Queue<string>(ids);

        while (left.TryDequeue(out var id))
        {
            if (Find(id) is not { IsGiven: false } asset || !held.TryAdd(id, asset))
                continue;

            // A profile names its zone or its route among its values, which its own uses do not tell.
            var json = AssetFiles.Write(asset);

            foreach (var used in Assets.Where(other => json.Contains($"\"{other.Id}\"", StringComparison.Ordinal)))
                left.Enqueue(used.Id);
        }

        var names = NamesOf(hidden);
        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var temporary = file + ".tmp";

        await using (var stream = File.Create(temporary))
        await using (var bundle = new ZipArchive(stream, ZipArchiveMode.Create))
        {
            foreach (var asset in held.Values)
            {
                var name = Unnamed(asset.Name, names);

                for (var copy = 2; !taken.Add(name + AssetFiles.ExtensionOf(asset.Kind)); copy++)
                    name = $"{Unnamed(asset.Name, names)} {copy}";

                await using var entry = await bundle.CreateEntry(name + AssetFiles.ExtensionOf(asset.Kind)).OpenAsync(cancellationToken).ConfigureAwait(false);
                await using var writer = new StreamWriter(entry);

                await writer.WriteAsync(Unnamed(AssetFiles.Write(asset), names, held.Keys).AsMemory(), cancellationToken).ConfigureAwait(false);
            }
        }

        File.Move(temporary, file, overwrite: true);

        return held.Count;
    }

    /// <summary>Reads the assets a file holds into a folder: one the project has already is left as it is, or comes beside it when it differs.</summary>
    /// <param name="file">The file.</param>
    /// <param name="folder">The folder, relative to the project's.</param>
    /// <param name="cancellationToken">Stops the reading.</param>
    /// <returns>The assets that came in.</returns>
    /// <exception cref="AssetFormatException">The file holds no asset, or one that does not read: none came in.</exception>
    public async Task<IReadOnlyList<Asset>> ImportBundleAsync(string file, string folder, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(file);

        var read = new List<(Asset Asset, string Json)>();

        try
        {
            await using var bundle = await ZipFile.OpenReadAsync(file, cancellationToken).ConfigureAwait(false);

            foreach (var entry in bundle.Entries.Take(MostEntries))
            {
                // By its bare name: a path in the file says nothing of where an asset goes.
                if (!AssetFiles.TryKindOf(entry.Name, out var kind, out var name) || NameProblem(name) is not null)
                    continue;

                if (entry.Length > MostEntryBytes)
                    throw new AssetFormatException($"{entry.Name} is too large for an asset.") { Kind = AssetProblemKind.NotAsset };

                using var reader = new StreamReader(await entry.OpenAsync(cancellationToken).ConfigureAwait(false));
                var json = await reader.ReadToEndAsync(cancellationToken).ConfigureAwait(false);

                read.Add((AssetFiles.Read(json, name, entry.Name, kind), json));
            }
        }
        catch (InvalidDataException exception)
        {
            throw new AssetFormatException(exception.Message) { Kind = AssetProblemKind.NotAsset };
        }

        if (read.Count is 0)
            throw new AssetFormatException($"{Path.GetFileName(file)} holds no asset.") { Kind = AssetProblemKind.NotAsset };

        // One that differs from the project's takes another id, which those of the file that use it follow.
        var ids = read.Where(one => Find(one.Asset.Id) is { } here && AssetFiles.Write(here) != AssetFiles.Write(one.Asset)).ToDictionary(one => one.Asset.Id, _ => NewId(), StringComparer.Ordinal);
        var imported = new List<Asset>();

        foreach (var (asset, json) in read)
        {
            if (!ids.ContainsKey(asset.Id) && Find(asset.Id) is not null)
                continue;

            var moved = ids.Aggregate(json, (text, id) => text.Replace($"\"{id.Key}\"", $"\"{id.Value}\"", StringComparison.Ordinal));
            var name = asset.Name;

            for (var copy = 2; IsTaken(asset.Kind, name); copy++)
                name = $"{asset.Name} {copy}";

            imported.Add(await SaveAsync(AssetFiles.Read(moved, name, asset.Path ?? "", asset.Kind) with { Path = null }, cancellationToken, folder).ConfigureAwait(false));
        }

        return imported;
    }

    private static string SafeName(string id)
    {
        return string.Concat(id.Select(letter => char.IsAsciiLetterOrDigit(letter) || letter is '-' or '_' ? letter : '_'));
    }

    private static Regex? NamesOf(IReadOnlyCollection<string> hidden)
    {
        var names = hidden.Where(name => name.Trim().Length > 2).Select(name => Regex.Escape(name.Trim())).ToList();

        return names.Count is 0 ? null : new Regex($@"(?<![\p{{L}}\p{{N}}])(?:{string.Join('|', names)})(?![\p{{L}}\p{{N}}])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }

    private static string Unnamed(string text, Regex? names)
    {
        var said = names?.Replace(text, "").Trim(' ', '-', '_') ?? text;

        return NameProblem(said) is null ? said : "D3B";
    }

    // Only what is said, never an id another asset goes by.
    private static string Unnamed(string json, Regex? names, IReadOnlyCollection<string> ids)
    {
        if (names is null || JsonNode.Parse(json) is not { } root)
            return json;

        Walk(root);

        return root.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });

        void Walk(JsonNode node)
        {
            switch (node)
            {
                case JsonObject held:
                    foreach (var child in held.Select(pair => pair.Value).OfType<JsonNode>().ToList())
                        Walk(child);

                    break;
                case JsonArray list:
                    foreach (var child in list.OfType<JsonNode>().ToList())
                        Walk(child);

                    break;
                case JsonValue value when value.TryGetValue<string>(out var text) && !ids.Contains(text) && names.IsMatch(text):
                    value.ReplaceWith(names.Replace(text, "").Trim());

                    break;
            }
        }
    }

    // A version lost never keeps an asset from being saved: what was asked is the saving.
    private void KeepVersion(string id, string file, string next)
    {
        try
        {
            if (!File.Exists(file) || File.ReadAllText(file) == next)
                return;

            var folder = Path.Combine(VersionsFolder, SafeName(id));

            Directory.CreateDirectory(folder);
            File.Copy(file, Path.Combine(folder, DateTime.UtcNow.ToString(VersionFormat, CultureInfo.InvariantCulture) + ".json"), overwrite: true);

            foreach (var old in VersionsOf(id).Skip(MostVersions))
                File.Delete(old.File);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Said by the saving itself if the folder is gone.
        }
    }
}
