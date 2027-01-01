namespace D3B.App.ViewModels.Prices;

/// <summary>An item the player holds whose price left its usual one (D785).</summary>
/// <param name="Name">The item, and how many are held.</param>
/// <param name="Detail">Its usual price, today's, and the days that tell.</param>
/// <param name="Change">How far it moved.</param>
/// <param name="IsUp">Whether it rose.</param>
internal sealed record PriceMoveViewModel(string Name, string Detail, string Change, bool IsUp);
