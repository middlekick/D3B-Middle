using D3B.Bot.Characters;

namespace D3B.Bot.Ledgers;

/// <summary>A sale or a purchase a bot leaves alone until its owner agrees to it: its price is far from the usual one (D757).</summary>
/// <param name="IsSale">Whether it is a sale, else a purchase.</param>
/// <param name="ServerId">The game server.</param>
/// <param name="Character">Who asked last.</param>
/// <param name="ItemId">The item.</param>
/// <param name="Quantity">The lot's size.</param>
/// <param name="Price">The price of the whole lot.</param>
/// <param name="Usual">What the lot is worth at the game's average price, 0 when it has none.</param>
/// <param name="At">When it was asked last.</param>
public sealed record UnusualOperation(bool IsSale, int ServerId, CharacterKey Character, int ItemId, int Quantity, long Price, long Usual, DateTimeOffset At)
{
    /// <summary>Gets what tells it from the others: an answer stands for the same lot size of the same item.</summary>
    public (bool IsSale, int ServerId, int ItemId, int Quantity) Key => (IsSale, ServerId, ItemId, Quantity);
}
