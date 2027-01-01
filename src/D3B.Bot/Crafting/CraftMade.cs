using D3B.Bot.Characters;

namespace D3B.Bot.Crafting;

/// <summary>A craft that succeeded, by the bot or by hand (D786).</summary>
/// <param name="Character">Who crafted.</param>
/// <param name="ServerId">The game server, 0 when D3B did not see it chosen.</param>
/// <param name="ItemId">The item.</param>
/// <param name="Count">How many were made.</param>
/// <param name="JobId">The profession that learned of it, 0 when none did.</param>
/// <param name="JobLevel">Its level before.</param>
/// <param name="Experience">What it learned.</param>
/// <param name="At">When.</param>
public sealed record CraftMade(CharacterKey Character, int ServerId, int ItemId, int Count, int JobId, int JobLevel, long Experience, DateTimeOffset At);
