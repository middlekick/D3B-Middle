namespace D3B.App.ViewModels.Teams;

/// <summary>A composition's results, in words (D802).</summary>
/// <param name="Members">Who was in it.</param>
/// <param name="Time">How many sessions, and how long.</param>
/// <param name="Fights">The fights an hour, and those lost.</param>
/// <param name="Received">The kamas received an hour.</param>
/// <param name="Loot">The loot's worth an hour.</param>
/// <param name="Experience">The experience an hour.</param>
internal sealed record TeamResultViewModel(string Members, string Time, string Fights, string Received, string Loot, string Experience);
