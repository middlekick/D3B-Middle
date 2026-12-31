namespace D3B.Bot.Prices;

/// <summary>A price read in an auction house, as a file shares it: this and nothing else (D720).</summary>
/// <param name="Server">The game server.</param>
/// <param name="Item">The item.</param>
/// <param name="Lot">The lot's size.</param>
/// <param name="Price">The lowest price of a whole lot.</param>
/// <param name="Date">When it was read, to the hour.</param>
public readonly record struct PriceEntry(int Server, int Item, int Lot, long Price, DateTimeOffset Date);
