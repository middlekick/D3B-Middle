namespace D3B.Studio.Assets;

/// <summary>An asset as it was before it was saved again (D821).</summary>
/// <param name="At">When it stopped being so.</param>
/// <param name="File">Its file.</param>
public sealed record AssetVersion(DateTimeOffset At, string File);
