using System.Runtime.InteropServices;

namespace D3B.Data.Mounts;

/// <summary>A fuel that fills a paddock's gauge (D721).</summary>
/// <remarks>Unmanaged and packed, as <see cref="Mount"/>.</remarks>
/// <param name="ItemId">The item.</param>
/// <param name="Gauge">The gauge it fills.</param>
/// <param name="Points">How much it adds.</param>
/// <param name="Cap">What it never fills the gauge above.</param>
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public readonly record struct PaddockFuel(int ItemId, PaddockGauge Gauge, int Points, int Cap);
