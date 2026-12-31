using MemoryPack;

namespace D3B.Data.Achievements;

/// <summary>The Dofus of the client and what gives each, with the achievements they come from and those these ask for (D715).</summary>
/// <remarks>Loaded once and shared: nothing in it changes.</remarks>
[MemoryPackable]
public sealed partial class DofusCatalog
{
    /// <summary>The name of the pack entry holding the catalog.</summary>
    public const string EntryName = "achievements/dofus";

    /// <summary>Gets the Dofus, in ascending order of item.</summary>
    public ReadOnlyMemory<DofusSource> Sources { get; }

    /// <summary>Gets the achievements that give them, and those these ask for in their turn; every objective is kept, under its text.</summary>
    public AchievementCatalog Achievements { get; }

    /// <summary>Initializes a new instance of the <see cref="DofusCatalog"/> class.</summary>
    /// <param name="sources">The Dofus, in strictly ascending order of item.</param>
    /// <param name="achievements">Their achievements.</param>
    /// <exception cref="ArgumentException">The Dofus are not in strictly ascending order.</exception>
    [MemoryPackConstructor]
    public DofusCatalog(ReadOnlyMemory<DofusSource> sources, AchievementCatalog achievements)
    {
        ArgumentNullException.ThrowIfNull(achievements);
        Tables.CheckAscending(sources.Span, static source => source.ItemId, nameof(sources));

        Sources = sources;
        Achievements = achievements;
    }
}
