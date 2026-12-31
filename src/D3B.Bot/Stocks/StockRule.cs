namespace D3B.Bot.Stocks;

/// <summary>An item, or a type of items, the owner keeps from leaving (D750).</summary>
/// <param name="Kind">What it keeps.</param>
/// <param name="ItemId">The item, or 0 for a whole type.</param>
/// <param name="TypeId">The type, or 0 for an item; only a protection may name one.</param>
/// <param name="ServerId">The server it holds on, or 0 for every one.</param>
/// <param name="CharacterId">The character it holds for, or 0 for every one; only a protection may name one.</param>
/// <param name="Quantity">How many, or 0 for a protection.</param>
/// <param name="Use">What a reservation is for.</param>
/// <param name="Profile">The one profile a reservation is for, or <see langword="null"/> for every one.</param>
/// <param name="CreatedAt">When it was made.</param>
public sealed record StockRule(StockRuleKind Kind, int ItemId, int TypeId, int ServerId, long CharacterId, long Quantity, StockUse Use, string? Profile, DateTimeOffset CreatedAt)
{
    /// <summary>Gets the rule's id, its rank too: of two reservations, the first is served first.</summary>
    public int Id { get; init; }

    /// <summary>Tells whether a use may take what this reservation sets aside.</summary>
    /// <param name="use">The use.</param>
    /// <param name="profile">The profile that asks, if any.</param>
    /// <returns>Whether it may.</returns>
    public bool Serves(StockUse use, string? profile)
    {
        return Kind is StockRuleKind.Reserve && (Profile is null ? Use == use && use is not StockUse.Other : Profile == profile);
    }
}
