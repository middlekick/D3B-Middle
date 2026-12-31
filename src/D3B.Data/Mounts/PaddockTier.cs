using System.Runtime.InteropServices;

namespace D3B.Data.Mounts;

/// <summary>A part of a paddock's gauge: the fuller the gauge, the faster it acts and empties (D721).</summary>
/// <remarks>Unmanaged and packed, as <see cref="Mount"/>.</remarks>
/// <param name="Cap">What the gauge holds at the top of the part.</param>
/// <param name="Points">What it loses at each beat while it holds no more than that.</param>
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public readonly record struct PaddockTier(int Cap, int Points);
