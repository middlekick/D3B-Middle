namespace D3B.Bot.Stocks;

/// <summary>A lot an account has on sale (D746).</summary>
/// <param name="AccountId">The account, whose characters see the same lots.</param>
/// <param name="Uid">The lot's own id.</param>
/// <param name="ServerId">The server of the character that first showed it.</param>
/// <param name="HouseId">The auction house, by its kind.</param>
/// <param name="ItemId">The item.</param>
/// <param name="Quantity">How many.</param>
/// <param name="Price">The price asked for the whole lot.</param>
/// <param name="EndsAt">When it comes back unsold.</param>
/// <param name="SeenAt">When it was last seen on sale.</param>
public sealed record KnownLot(long AccountId, int Uid, int ServerId, int HouseId, int ItemId, int Quantity, long Price, DateTimeOffset EndsAt, DateTimeOffset SeenAt)
{
    /// <summary>How long a lot stays on sale: the houses all say 672 hours.</summary>
    public static readonly TimeSpan Life = TimeSpan.FromHours(672);

    /// <summary>Gets when it was put on sale, or its price last changed.</summary>
    public DateTimeOffset PutAt => EndsAt - Life;
}
