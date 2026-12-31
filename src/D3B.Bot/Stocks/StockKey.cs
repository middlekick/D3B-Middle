namespace D3B.Bot.Stocks;

/// <summary>Whose objects, and where (D747).</summary>
/// <param name="Place">The place.</param>
/// <param name="AccountId">The account.</param>
/// <param name="ServerId">The game server.</param>
/// <param name="CharacterId">The character, or 0 for a place the account's characters share.</param>
public readonly record struct StockKey(StockPlace Place, long AccountId, int ServerId, long CharacterId = 0);
