using System.Runtime.InteropServices;

namespace D3B.Data.Items;

/// <summary>A characteristic an equipment may be rolled with, or that a smithmagic rune gives (D670).</summary>
/// <remarks>Unmanaged and packed, as every row of a pack's table. The effect says the characteristic, its sign and the weight of a point.</remarks>
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public readonly struct ItemLine
{
    /// <summary>Gets the item's id.</summary>
    public int ItemId { get; }

    /// <summary>Gets the effect's id.</summary>
    public int EffectId { get; }

    /// <summary>Gets the least the effect is rolled at.</summary>
    public int Min { get; }

    /// <summary>Gets the most the effect is rolled at, the least again for a value that never varies.</summary>
    public int Max { get; }

    /// <summary>Initializes a new instance of the <see cref="ItemLine"/> struct.</summary>
    /// <param name="itemId">The item's id.</param>
    /// <param name="effectId">The effect's id.</param>
    /// <param name="min">The least the effect is rolled at.</param>
    /// <param name="max">The most the effect is rolled at.</param>
    public ItemLine(int itemId, int effectId, int min, int max)
    {
        ItemId = itemId;
        EffectId = effectId;
        Min = min;
        Max = max;
    }
}
