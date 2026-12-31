using System.Runtime.InteropServices;

namespace D3B.Data.Mounts;

/// <summary>Two mounts whose young may be of another kind (D721); which is the male does not matter.</summary>
/// <remarks>Unmanaged and packed, as <see cref="Mount"/>.</remarks>
/// <param name="First">The item of one.</param>
/// <param name="Second">The item of the other.</param>
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public readonly record struct MountPair(int First, int Second);
