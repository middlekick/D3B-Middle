using System.Runtime.InteropServices;

namespace D3B.Data.Mounts;

/// <summary>A mount of the client's <c>RidesDataRoot</c>, and the pairs it is born of (D721).</summary>
/// <remarks>Unmanaged and packed: MemoryPack copies an array of it as raw bytes, so its layout is part of the pack format.</remarks>
/// <param name="ItemId">The item it is, in the bags as in the paddocks.</param>
/// <param name="RideId">The client's identifier of it, by which another names its parents.</param>
/// <param name="Species">Its species, a <see cref="MountSpecies"/>.</param>
/// <param name="Generation">Its generation, from 1, the wild ones, to 10.</param>
/// <param name="FirstPair">The index of its first pair of parents.</param>
/// <param name="PairCount">How many pairs of parents it may be born of; 0 for a wild one.</param>
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public readonly record struct Mount(int ItemId, int RideId, MountSpecies Species, int Generation, int FirstPair, int PairCount)
{
    /// <summary>Gets whether it is caught rather than bred.</summary>
    public bool IsWild => PairCount is 0;
}
