namespace D3B.App.Hosting;

/// <summary>Whether Windows says what the toasts do while the app is not in front, off until the owner asks (D798).</summary>
/// <param name="IsOn">Whether it does.</param>
/// <param name="ShowsNames">Whether the characters' names show in them.</param>
internal sealed record NoticeChoice(bool IsOn = false, bool ShowsNames = false);
