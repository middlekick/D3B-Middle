using D3B.Data.Mounts;

namespace D3B.Bot.Breeding;

/// <summary>A mount of an account, in the stable, in a paddock or an item somewhere, as the server last described it (D723).</summary>
/// <param name="Id">The server's name for it.</param>
/// <param name="ItemId">The item it is, as <see cref="Mount.ItemId"/>.</param>
/// <param name="Level">Its level, on which its chances to breed another kind depend.</param>
/// <param name="IsMale">Whether it is a male.</param>
/// <param name="IsSterile">Whether it bred already.</param>
/// <param name="IsSenile">Whether it never breeds, nor is cloned.</param>
/// <param name="Love">Its love.</param>
/// <param name="Maturity">Its maturity.</param>
/// <param name="Stamina">Its stamina.</param>
/// <param name="Serenity">Its serenity, which says what of the three may rise.</param>
/// <param name="Paddock">The paddock it is in, or <see cref="Stable.Place"/>, <see cref="Stable.Bags"/>, <see cref="Stable.Bank"/> or <see cref="Stable.HavenBag"/>.</param>
public sealed record OwnedMount(string Id, int ItemId, int Level, bool IsMale, bool IsSterile, bool IsSenile, int Love, int Maturity, int Stamina, int Serenity, int Paddock)
{
    /// <summary>Gets whether it is an item, whose sex and gauges are not told apart: it goes to the stable first.</summary>
    public bool IsPacked => Paddock < Stable.Place;

    /// <summary>Gets whether it can still breed.</summary>
    public bool IsFertile => !IsSterile && !IsSenile;

    /// <summary>Gets whether it can breed now.</summary>
    public bool IsReady => IsFertile && Love >= MountCatalog.FullGauge && IsGrown;

    /// <summary>Gets whether its stamina and its maturity are full, its love alone left.</summary>
    public bool IsGrown => Maturity >= MountCatalog.FullGauge && Stamina >= MountCatalog.FullGauge;
}
