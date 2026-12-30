using Microsoft.Extensions.Logging;

namespace D3B.Bot.Crafting;

/// <summary>The crafts' log messages, each naming its bot by its character's id.</summary>
internal static partial class CraftLog
{
    [LoggerMessage(Level = LogLevel.Information, Message = "Bot {Character}: crafted {Count} of item {Item}")]
    public static partial void Crafted(ILogger logger, long character, int count, int item);

    [LoggerMessage(Level = LogLevel.Information, Message = "Bot {Character}: gets {Amount} of item {Item} by {Source}")]
    public static partial void Gets(ILogger logger, long character, int amount, int item, CraftSource source);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Bot {Character}: item {Item} cannot be had by {Source}: {Reason}")]
    public static partial void Failed(ILogger logger, long character, int item, CraftSource source, string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Bot {Character}: leaves item {Item}, item {Missing} lacks")]
    public static partial void Left(ILogger logger, long character, int item, int missing);
}
