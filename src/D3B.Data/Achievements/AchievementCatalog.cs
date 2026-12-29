using MemoryPack;

namespace D3B.Data.Achievements;

/// <summary>Achievements of the client: those asking for monsters beaten with a challenge won (D643), or those asking for quests finished (D647).</summary>
/// <remarks>The pack holds one catalog for each; the client's others are left out: nothing of the bot reads them. Loaded once and shared: nothing in it changes.</remarks>
[MemoryPackable]
public sealed partial class AchievementCatalog
{
    /// <summary>The name of the pack entry holding the monsters' achievements.</summary>
    public const string EntryName = "achievements/catalog";

    /// <summary>The name of the pack entry holding the quests' achievements.</summary>
    public const string QuestsEntryName = "achievements/quests";

    /// <summary>Gets the achievements, in ascending order of identifier.</summary>
    public ReadOnlyMemory<Achievement> Achievements { get; }

    /// <summary>Gets their objectives, sliced by <see cref="Achievement.FirstObjective"/> and <see cref="Achievement.ObjectiveCount"/>.</summary>
    public ReadOnlyMemory<AchievementObjective> Objectives { get; }

    /// <summary>Gets the categories the achievements are filed under, in ascending order of identifier.</summary>
    public ReadOnlyMemory<AchievementCategory> Categories { get; }

    /// <summary>Initializes a new instance of the <see cref="AchievementCatalog"/> class.</summary>
    /// <param name="achievements">The achievements, in strictly ascending order of identifier.</param>
    /// <param name="objectives">Their objectives, in the order of their slices.</param>
    /// <param name="categories">Their categories, in strictly ascending order of identifier.</param>
    /// <exception cref="ArgumentException">A table is not in strictly ascending order, or its slices do not follow one another.</exception>
    [MemoryPackConstructor]
    public AchievementCatalog(ReadOnlyMemory<Achievement> achievements, ReadOnlyMemory<AchievementObjective> objectives, ReadOnlyMemory<AchievementCategory> categories)
    {
        Tables.CheckAscending(achievements.Span, static achievement => achievement.Id, nameof(achievements));
        Tables.CheckAscending(categories.Span, static category => category.Id, nameof(categories));
        Tables.CheckSlices(achievements.Span, static achievement => (achievement.FirstObjective, achievement.ObjectiveCount), objectives.Length, nameof(objectives));

        Achievements = achievements;
        Objectives = objectives;
        Categories = categories;
    }

    /// <summary>Gets what an achievement asks for.</summary>
    /// <param name="achievement">An achievement of the catalog.</param>
    /// <returns>Its objectives.</returns>
    public ReadOnlySpan<AchievementObjective> ObjectivesOf(in Achievement achievement)
    {
        return Objectives.Span.Slice(achievement.FirstObjective, achievement.ObjectiveCount);
    }
}
