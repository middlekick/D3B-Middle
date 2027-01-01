namespace D3B.App.ViewModels.Prices;

/// <summary>One try at a dungeon, in the dungeons' list (D774).</summary>
/// <param name="Name">When, by whom and how it ended.</param>
/// <param name="Detail">The rooms, the time, what it gave and took.</param>
/// <param name="Problem">What stopped it, empty for one gone through.</param>
internal sealed record DungeonTryViewModel(string Name, string Detail, string Problem);
