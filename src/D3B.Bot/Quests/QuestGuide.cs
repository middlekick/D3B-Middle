using System.Net.Http.Headers;
using System.Text.RegularExpressions;
using D3B.Data;
using D3B.Data.Quests;
using D3B.Data.Texts;

namespace D3B.Bot.Quests;

/// <summary>Reads a quest's page on the French players' guide « Dofus pour les noobs », for the steps the game's tables do not place (D663).</summary>
/// <remarks>
/// The owner's idea. A page is read only when a quest needs it, one at a time and seconds apart, by a client that says what it is; it is
/// kept on this computer alone, and of it the bot takes the positions and the names. The site's text is shown nowhere: the panel links to it.
/// </remarks>
public sealed partial class QuestGuide : IDisposable
{
    private const string Language = "fr";
    private const string Index = "sitemap.xml";
    private const int MostPageBytes = 8 * 1024 * 1024;

    private static readonly Uri _site = new("https://www.dofuspourlesnoobs.com/");
    private static readonly TimeSpan _between = TimeSpan.FromSeconds(6);
    private static readonly TimeSpan _keptFor = TimeSpan.FromDays(30);

    // How the site writes a letter's accent in a page's address: "eacute" for é.
    private static readonly string[] _accents = ["eacute", "egrave", "ecirc", "euml", "agrave", "acirc", "auml", "aacute", "icirc", "iuml", "ocirc", "ouml", "ugrave", "ucirc", "uuml", "ccedil", "ntilde"];

    private readonly HttpClient _http;
    private readonly GameTables _tables;
    private readonly GameTexts _texts;
    private readonly TimeProvider _time;
    private readonly string _directory;
    private readonly SemaphoreSlim _turn = new(1);
    private readonly Dictionary<int, GuidePage?> _read = [];
    private readonly Lazy<Dictionary<string, int[]>> _npcs;
    private readonly Lazy<Dictionary<string, int>> _items;
    private Dictionary<string, string>? _pages;
    private DateTimeOffset? _askedAt;

    /// <summary>Gets who reads the quests' texts, the game's as the guide's (D677).</summary>
    public QuestReader Reader { get; }

    /// <summary>Gets where the pages read are kept.</summary>
    public static string DefaultDirectory => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "D3B", "guide");

    /// <summary>Initializes a new instance of the <see cref="QuestGuide"/> class.</summary>
    /// <param name="http">Who asks the site; owned from here on.</param>
    /// <param name="tables">The pack's tables, for the NPCs and the items named.</param>
    /// <param name="texts">The pack's texts, whose French names the site uses.</param>
    /// <param name="time">The clock.</param>
    /// <param name="directory">Where the pages read are kept.</param>
    public QuestGuide(HttpClient http, GameTables tables, GameTexts texts, TimeProvider time, string directory)
    {
        ArgumentNullException.ThrowIfNull(http);
        ArgumentNullException.ThrowIfNull(tables);
        ArgumentNullException.ThrowIfNull(texts);
        ArgumentNullException.ThrowIfNull(time);
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);

        _http = http;
        _http.MaxResponseContentBufferSize = MostPageBytes;
        _http.DefaultRequestHeaders.UserAgent.Clear();
        _http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("D3B", "1"));
        _tables = tables;
        _texts = texts;
        _time = time;
        _directory = directory;
        Reader = new QuestReader(tables, texts);
        _npcs = new Lazy<Dictionary<string, int[]>>(() => _tables.Npcs.Npcs.ToArray()
            .Select(npc => (npc.Id, Name: NameOf(npc.NameId)))
            .Where(npc => npc.Name.Length > 0)
            .GroupBy(npc => npc.Name, npc => npc.Id, StringComparer.Ordinal)
            .ToDictionary(named => named.Key, named => named.ToArray(), StringComparer.Ordinal));
        _items = new Lazy<Dictionary<string, int>>(() => _tables.Items.Items.ToArray()
            .Select(item => (item.Id, Name: NameOf(item.NameId)))
            .Where(item => item.Name.Length > 0)
            .GroupBy(item => item.Name, item => item.Id, StringComparer.Ordinal)
            .ToDictionary(named => named.Key, named => named.Min(), StringComparer.Ordinal));
    }

    private static string KeyOf(string name)
    {
        return Other().Replace(GuidePage.Fold(name.Replace("œ", "oe", StringComparison.OrdinalIgnoreCase).Replace("æ", "ae", StringComparison.OrdinalIgnoreCase)), "");
    }

    private static string KeyOfAddress(string address)
    {
        var key = Path.GetFileNameWithoutExtension(address).ToLowerInvariant().Replace("oelig", "oe", StringComparison.Ordinal).Replace("aelig", "ae", StringComparison.Ordinal);

        foreach (var accent in _accents)
            key = key.Replace(accent, accent[..1], StringComparison.Ordinal);

        return Other().Replace(key, "");
    }

    /// <summary>Finds what a quest's page says.</summary>
    /// <param name="quest">The quest.</param>
    /// <param name="cancellationToken">Cancels the reading.</param>
    /// <returns>What is kept of the page; null when the site has none, or does not answer.</returns>
    public async Task<GuidePage?> FindAsync(Quest quest, CancellationToken cancellationToken)
    {
        await _turn.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            if (_read.TryGetValue(quest.Id, out var read))
                return read;

            if (_pages is null && await AskAsync(Index, cancellationToken).ConfigureAwait(false) is { } index)
            {
                _pages = Address().Matches(index).Select(match => match.Groups[1].Value)
                    .GroupBy(KeyOfAddress, StringComparer.Ordinal)
                    .ToDictionary(pages => pages.Key, pages => pages.First(), StringComparer.Ordinal);
            }

            if (_pages is null)
                return null;

            if (!_pages.TryGetValue(KeyOf(NameOf(quest.NameId)), out var address))
                return _read[quest.Id] = null;

            // A site that does not answer is asked again for the next quest that needs it; its silence says nothing of the page.
            return await AskAsync(address, cancellationToken).ConfigureAwait(false) is { } html
                ? _read[quest.Id] = GuidePage.Read(new Uri(_site, address), html, _npcs.Value, _items.Value, Reader)
                : null;
        }
        finally
        {
            _turn.Release();
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _http.Dispose();
        _turn.Dispose();
    }

    private string NameOf(int nameId)
    {
        return _texts.TryGet(Language, nameId, out var name) ? GuidePage.Fold(name).Trim() : "";
    }

    private async Task<string?> AskAsync(string address, CancellationToken cancellationToken)
    {
        // Letters, digits, points and hyphens alone, as the index is read: no address leads out of the directory.
        var kept = Path.Combine(_directory, address);

        try
        {
            if (File.Exists(kept) && _time.GetUtcNow() - File.GetLastWriteTimeUtc(kept) < _keptFor)
                return await File.ReadAllTextAsync(kept, cancellationToken).ConfigureAwait(false);

            if (_askedAt is { } asked && asked + _between - _time.GetUtcNow() is var wait && wait > TimeSpan.Zero)
                await Task.Delay(wait, _time, cancellationToken).ConfigureAwait(false);

            _askedAt = _time.GetUtcNow();

            var answer = await _http.GetStringAsync(new Uri(_site, address), cancellationToken).ConfigureAwait(false);

            Directory.CreateDirectory(_directory);
            await File.WriteAllTextAsync(kept, answer, cancellationToken).ConfigureAwait(false);

            return answer;
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or UnauthorizedAccessException || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            return null;
        }
    }

    [GeneratedRegex(@"<loc>\s*https?://www\.dofuspourlesnoobs\.com/([\w-]+\.html)\s*</loc>", RegexOptions.None, 5_000)]
    private static partial Regex Address();

    [GeneratedRegex("[^a-z0-9]", RegexOptions.None, 1_000)]
    private static partial Regex Other();
}
