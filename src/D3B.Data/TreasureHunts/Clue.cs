using System.Runtime.InteropServices;

namespace D3B.Data.TreasureHunts;

/// <summary>A clue a treasure hunt sends the character to: one of the client's <c>PointsOfInterestDataRoot</c>, which says its name and no map (D658).</summary>
/// <remarks>Unmanaged and packed, as every row of a pack's table.</remarks>
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public readonly struct Clue
{
    /// <summary>Gets the clue's id, as the server names it.</summary>
    public int Id { get; }

    /// <summary>Gets the text of its name.</summary>
    public int NameId { get; }

    /// <summary>Initializes a new instance of the <see cref="Clue"/> struct.</summary>
    /// <param name="id">The clue's id.</param>
    /// <param name="nameId">The text of its name.</param>
    public Clue(int id, int nameId)
    {
        Id = id;
        NameId = nameId;
    }
}
