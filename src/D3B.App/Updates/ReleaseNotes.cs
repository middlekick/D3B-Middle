using System.Text.Json;

namespace D3B.App.Updates;

/// <summary>What this version brings, what it is known to miss, and what no one saw in game yet (D763).</summary>
/// <remarks>Read from <c>release.json</c>, written again at each delivery, whose script refuses another number than its own.</remarks>
/// <param name="Test">The delivery's number.</param>
/// <param name="News">What it brings.</param>
/// <param name="Known">What it is known to miss.</param>
/// <param name="Trial">What is still to be confirmed in game, by page.</param>
/// <param name="Seen">What was seen to work in game.</param>
internal sealed record ReleaseNotes(int Test, IReadOnlyList<ReleaseNote> News, IReadOnlyList<ReleaseNote> Known, IReadOnlyList<ReleaseNote> Trial, IReadOnlyList<ReleaseNote> Seen)
{
    private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web);

    /// <summary>Gets this version's.</summary>
    public static ReleaseNotes Current { get; } = Read();

    private static ReleaseNotes Read()
    {
        using var stream = typeof(ReleaseNotes).Assembly.GetManifestResourceStream("release.json")!;

        return JsonSerializer.Deserialize<ReleaseNotes>(stream, _json)!;
    }
}
