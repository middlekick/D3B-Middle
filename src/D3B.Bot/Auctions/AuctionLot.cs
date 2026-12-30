namespace D3B.Bot.Auctions;

/// <summary>A lot on sale: so many objects of an offer, at a price (D702).</summary>
/// <param name="Uid">The offer's.</param>
/// <param name="Size">The lot's size.</param>
/// <param name="Price">The price of the whole lot.</param>
public readonly record struct AuctionLot(int Uid, int Size, long Price)
{
    /// <summary>Chooses the lot to buy next: the one whose objects still wanted come the cheapest, the largest of equals.</summary>
    /// <remarks>A lot larger than what is wanted counts for what is wanted alone: ten at 50 kamas beat three at 20 each, not three at 15.</remarks>
    /// <param name="lots">The lots on sale.</param>
    /// <param name="wanted">How many objects are still wanted.</param>
    /// <param name="limit">The most one object wanted is bought at.</param>
    /// <param name="budget">What the profile lets be spent still.</param>
    /// <param name="kamas">What the character has.</param>
    /// <param name="room">How many objects the bags have room for.</param>
    /// <param name="reason">Why there is none.</param>
    /// <returns>The lot, or <see langword="null"/>.</returns>
    public static AuctionLot? Choose(IEnumerable<AuctionLot> lots, int wanted, long limit, long budget, long kamas, long room, out UnboughtReason reason)
    {
        ArgumentNullException.ThrowIfNull(lots);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(wanted);

        var left = lots.Where(lot => lot.Price > 0).ToList();

        reason = UnboughtReason.NoOffer;

        foreach (var (holds, otherwise) in new (Func<AuctionLot, bool> Holds, UnboughtReason Otherwise)[]
        {
            (lot => lot.Price <= limit * Math.Min(lot.Size, wanted), UnboughtReason.TooDear),
            (lot => lot.Price <= budget, UnboughtReason.Budget),
            (lot => lot.Price <= kamas, UnboughtReason.Kamas),
            (lot => lot.Size <= room, UnboughtReason.NoRoom),
        })
        {
            if (left.Count is 0)
                return null;

            left.RemoveAll(lot => !holds(lot));
            reason = otherwise;
        }

        return left.Count is 0 ? null : left.OrderBy(lot => (decimal)lot.Price / Math.Min(lot.Size, wanted)).ThenByDescending(lot => lot.Size).First();
    }
}
