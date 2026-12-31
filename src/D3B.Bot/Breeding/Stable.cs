using System.Collections.Immutable;

namespace D3B.Bot.Breeding;

/// <summary>The mounts of an account on a server, as last read (D723).</summary>
/// <param name="ServerId">The game server, 0 for one D3B did not see chosen.</param>
/// <param name="At">When the stable was read, or <see langword="null"/> when they never were.</param>
/// <param name="Mounts">The mounts, by the server's name for each.</param>
/// <param name="Paddocks">The paddocks, by number.</param>
public sealed record Stable(int ServerId, DateTimeOffset? At, ImmutableDictionary<string, OwnedMount> Mounts, ImmutableSortedDictionary<int, PaddockReading> Paddocks)
{
    /// <summary>What <see cref="OwnedMount.Paddock"/> is for a mount of the stable.</summary>
    public const int Place = 0;

    /// <summary>What it is for a mount that is an item of the bags.</summary>
    public const int Bags = -1;

    /// <summary>What it is for a mount that is an item of the bank.</summary>
    public const int Bank = -2;

    /// <summary>What it is for a mount that is an item of the haven bag.</summary>
    public const int HavenBag = -3;

    /// <summary>Gives an account's mounts before any is read.</summary>
    /// <param name="serverId">The game server.</param>
    /// <returns>None.</returns>
    public static Stable Empty(int serverId)
    {
        return new Stable(serverId, null, ImmutableDictionary<string, OwnedMount>.Empty, ImmutableSortedDictionary<int, PaddockReading>.Empty);
    }

    /// <summary>Puts mounts somewhere, all of those there when told so.</summary>
    /// <param name="place">The paddock, or one of the places above.</param>
    /// <param name="mounts">The mounts read there.</param>
    /// <param name="isWhole">Whether they are all that is there: the others known there left.</param>
    /// <returns>The mounts then.</returns>
    public Stable With(int place, IEnumerable<OwnedMount> mounts, bool isWhole)
    {
        ArgumentNullException.ThrowIfNull(mounts);

        var kept = isWhole ? Mounts.RemoveRange(Mounts.Values.Where(mount => mount.Paddock == place).Select(mount => mount.Id)) : Mounts;

        return this with { Mounts = kept.SetItems(mounts.Select(mount => KeyValuePair.Create(mount.Id, mount with { Paddock = place }))) };
    }
}
