namespace D3B.App.Hosting;

/// <summary>What was expected of a result as it was started, compared with what its sessions took (D826).</summary>
/// <param name="At">When.</param>
/// <param name="Way">The way, in words.</param>
/// <param name="Least">The shortest expected, in seconds; <see langword="null"/> when nothing told.</param>
/// <param name="Most">The longest expected.</param>
/// <param name="Cost">The kamas expected to be paid.</param>
internal sealed record TargetPlan(DateTimeOffset At, string Way, long? Least, long? Most, long Cost);
