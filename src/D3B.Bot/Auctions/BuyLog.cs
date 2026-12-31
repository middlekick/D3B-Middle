using Microsoft.Extensions.Logging;

namespace D3B.Bot.Auctions;

/// <summary>The purchases' log messages, each naming its bot by its character's id.</summary>
internal static partial class BuyLog
{
    [LoggerMessage(Level = LogLevel.Information, Message = "Bot {Character}: bought a lot of {Quantity} of item {Item} for {Price} kamas, {Left} left to spend")]
    public static partial void Bought(ILogger logger, long character, int quantity, int item, long price, long left);

    [LoggerMessage(Level = LogLevel.Information, Message = "Bot {Character}: would buy a lot of {Quantity} of item {Item} for {Price} kamas")]
    public static partial void Would(ILogger logger, long character, int quantity, int item, long price);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Bot {Character}: the purchase of {Quantity} of item {Item} for {Price} kamas was cut before its answer, and is taken as made")]
    public static partial void Unanswered(ILogger logger, long character, int quantity, int item, long price);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Bot {Character}: {Quantity} of item {Item} not bought, {Reason}")]
    public static partial void Unbought(ILogger logger, long character, int quantity, int item, UnboughtReason reason);
}
