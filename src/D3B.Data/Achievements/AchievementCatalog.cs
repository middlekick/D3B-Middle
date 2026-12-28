using MemoryPack;

namespace D3B.Data.Achievements;

/// <summary>The client's achievements that ask for monsters beaten with a challenge won, in the pack since format 19 (D643).</summary>
/// <remarks>The others are left out: nothing of the bot reads them. Loaded once and shared: nothing in it changes.</remarks>
[MemoryPackable]
public sealed partial class AchievementCatalog
{
    /// <summary>The name of the pack entry holding the catalog.</summary>
    public const string EntryName = "achievements/catalog";

    /// <summary>Gets the achievements, in ascending order of identifier.</summary>
    public ReadOnlyMemory<Achievement> Achievements { get; }

    /// <summary>Gets their objectives, sliced by <see cref="Achievement.FirstObjective"/> and <see cref="Achievement.ObjectiveCount"/>.</summary>
    public ReadOnlyMemory<AchievementObjective> Objectives { get; }

    /// <summary>Initializes a new instance of the <see cref="AchievementCatalog"/> class.</summary>
    /// <param name="achievements">The achievements, in strictly ascending order of identifier.</param>
    /// <param name="objectives">Their objectives, in the order of their slices.</param>
    /// <exception cref="ArgumentException">The table is not in strictly ascending order, or its slices do not follow one another.</exception>
    [MemoryPackConstructor]
    public AchievementCatalog(ReadOnlyMemory<Achievement> achievements, ReadOnlyMemory<AchievementObjective> objectives)
    {
        Tables.CheckAscending(achievements.Span, static achievement => achievement.Id, nameof(achievements));
        Tables.CheckSlices(achievements.Span, static achievement => (achievement.FirstObjective, achievement.ObjectiveCount), objectives.Length, nameof(objectives));

        Achievements = achievements;
        Objectives = objectives;
    }

    /// <summary>Gets what an achievement asks for.</summary>
    /// <param name="achievement">An achievement of the catalog.</param>
    /// <returns>Its objectives.</returns>
    public ReadOnlySpan<AchievementObjective> ObjectivesOf(in Achievement achievement)
    {
        return Objectives.Span.Slice(achievement.FirstObjective, achievement.ObjectiveCount);
    }
}
