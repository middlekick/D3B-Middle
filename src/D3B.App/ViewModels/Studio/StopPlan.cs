namespace D3B.App.ViewModels.Studio;

/// <summary>A stop planned (D796).</summary>
/// <param name="Scope">Who it stops.</param>
/// <param name="At">When; <see langword="null"/> for once every character is done.</param>
/// <param name="AccountId">The character's account, for a stop of one or of its team.</param>
/// <param name="CharacterId">The character.</param>
internal sealed record StopPlan(StopScope Scope, DateTimeOffset? At, long AccountId = 0, long CharacterId = 0);
