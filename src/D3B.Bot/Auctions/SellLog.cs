using Microsoft.Extensions.Logging;

namespace D3B.Bot.Auctions;

/// <summary>The sale's log messages, each naming its bot by its character's id.</summary>
internal static partial class SellLog
{
    [LoggerMessage(Level = LogLevel.Information, Message = "Bot {Character}: put a lot of {Quantity} of item {Item} on sale at {Price} kamas")]
    public static partial void OnSale(ILogger logger, long character, int quantity, int item, long price);

    [LoggerMessage(Level = LogLevel.Information, Message = "Bot {Character}: would put a lot of {Quantity} of item {Item} on sale at {Price} kamas")]
    public static partial void Would(ILogger logger, long character, int quantity, int item, long price);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Bot {Character}: leaves item {Item} unsold, {Reason}")]
    public static partial void Unsold(ILogger logger, long character, int item, UnsoldReason reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Bot {Character}: the {House} house takes no more lots, {Items} items left")]
    public static partial void Full(ILogger logger, long character, AuctionHouseKind house, int items);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Bot {Character}: the house did not show what is out of the bags")]
    public static partial void NoSources(ILogger logger, long character);

    [LoggerMessage(Level = LogLevel.Information, Message = "Bot {Character}: took {Quantity} of item {Item} out of the bank to sell")]
    public static partial void Took(ILogger logger, long character, int quantity, int item);

    [LoggerMessage(Level = LogLevel.Information, Message = "Bot {Character}: sale over, {Lots} lots of {Items} items for {Kamas} kamas, {Unsold} items left unsold")]
    public static partial void Over(ILogger logger, long character, int lots, int items, long kamas, int unsold);
}
