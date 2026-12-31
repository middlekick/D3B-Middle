namespace D3B.Bot.Prices;

/// <summary>The coefficient an item was crushed at, as a file shares it: this and nothing else (D720).</summary>
/// <param name="Server">The game server.</param>
/// <param name="Item">The item.</param>
/// <param name="Percent">The coefficient, in percent.</param>
/// <param name="Date">When it was crushed, to the hour.</param>
public readonly record struct CrushEntry(int Server, int Item, double Percent, DateTimeOffset Date);
