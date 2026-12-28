using System.Collections.Frozen;
using MemoryPack;

namespace D3B.Data.Quests;

/// <summary>The client's quests, what their steps ask for and where they start, in the pack since format 19 (D643).</summary>
/// <remarks>
/// The events' quests are left out, the Almanax's aside: they start only while their event lasts. Sorted by identifier and
/// found by binary search. Loaded once and shared: nothing in it changes.
/// </remarks>
[MemoryPackable]
public sealed partial class QuestCatalog
{
    /// <summary>The name of the pack entry holding the catalog.</summary>
    public const string EntryName = "quests/catalog";

    private FrozenDictionary<int, long[]>? _mapsByNpc;

    /// <summary>Gets the quests, in ascending order of identifier.</summary>
    public ReadOnlyMemory<Quest> Quests { get; }

    /// <summary>Gets their objectives, sliced by <see cref="Quest.FirstObjective"/> and <see cref="Quest.ObjectiveCount"/>.</summary>
    public ReadOnlyMemory<QuestObjective> Objectives { get; }

    /// <summary>Gets where they start, sliced by <see cref="Quest.FirstStart"/> and <see cref="Quest.StartCount"/>.</summary>
    public ReadOnlyMemory<QuestStart> Starts { get; }

    /// <summary>Gets each quest's start criterion as the client writes it, in the order of <see cref="Quests"/>; empty when it has none.</summary>
    public ReadOnlyMemory<string> Criteria { get; }

    /// <summary>Gets the categories, in ascending order of identifier.</summary>
    public ReadOnlyMemory<QuestCategory> Categories { get; }

    /// <summary>Initializes a new instance of the <see cref="QuestCatalog"/> class.</summary>
    /// <param name="quests">The quests, in strictly ascending order of identifier.</param>
    /// <param name="objectives">Their objectives, in the order of their slices.</param>
    /// <param name="starts">Where they start, in the order of their slices.</param>
    /// <param name="criteria">Their start criteria, one a quest.</param>
    /// <param name="categories">The categories, in strictly ascending order of identifier.</param>
    /// <exception cref="ArgumentException">A table is not in strictly ascending order, slices do not follow one another, or a quest lacks its criterion.</exception>
    [MemoryPackConstructor]
    public QuestCatalog(ReadOnlyMemory<Quest> quests, ReadOnlyMemory<QuestObjective> objectives, ReadOnlyMemory<QuestStart> starts, ReadOnlyMemory<string> criteria, ReadOnlyMemory<QuestCategory> categories)
    {
        Tables.CheckAscending(quests.Span, static quest => quest.Id, nameof(quests));
        Tables.CheckAscending(categories.Span, static category => category.Id, nameof(categories));
        Tables.CheckSlices(quests.Span, static quest => (quest.FirstObjective, quest.ObjectiveCount), objectives.Length, nameof(objectives));
        Tables.CheckSlices(quests.Span, static quest => (quest.FirstStart, quest.StartCount), starts.Length, nameof(starts));

        if (criteria.Length != quests.Length)
            throw new ArgumentException($"{criteria.Length} start criteria for {quests.Length} quests.", nameof(criteria));

        Quests = quests;
        Objectives = objectives;
        Starts = starts;
        Criteria = criteria;
        Categories = categories;
    }

    /// <summary>Finds a quest.</summary>
    /// <param name="id">The client's identifier.</param>
    /// <param name="quest">The quest, when found.</param>
    /// <returns>Whether the table holds it.</returns>
    public bool TryGetQuest(int id, out Quest quest)
    {
        return Tables.TryFind(Quests.Span, id, static quest => quest.Id, out quest);
    }

    /// <summary>Gets what a quest asks for.</summary>
    /// <param name="quest">A quest of the catalog.</param>
    /// <returns>Its objectives, step after step.</returns>
    public ReadOnlySpan<QuestObjective> ObjectivesOf(in Quest quest)
    {
        return Objectives.Span.Slice(quest.FirstObjective, quest.ObjectiveCount);
    }

    /// <summary>Gets where a quest starts.</summary>
    /// <param name="quest">A quest of the catalog.</param>
    /// <returns>The places; none when the client gives none, as for a wanted notice.</returns>
    public ReadOnlySpan<QuestStart> StartsOf(in Quest quest)
    {
        return Starts.Span.Slice(quest.FirstStart, quest.StartCount);
    }

    /// <summary>Gets a quest's start criterion.</summary>
    /// <param name="id">The client's identifier.</param>
    /// <returns>The criterion as the client writes it; empty when the quest has none or the table lacks it.</returns>
    public string CriterionOf(int id)
    {
        var index = Tables.IndexOf(Quests.Span, id, static quest => quest.Id);

        return index >= 0 ? Criteria.Span[index] : "";
    }

    /// <summary>Gets the maps the quests name an NPC on, for an objective that names the NPC alone.</summary>
    /// <param name="npcId">The NPC, by id in the client's tables.</param>
    /// <returns>The maps; none when no quest places it.</returns>
    public IReadOnlyList<long> MapsOfNpc(int npcId)
    {
        var maps = _mapsByNpc ??= Starts.ToArray().Select(start => (start.NpcId, start.MapId))
            .Concat(Objectives.ToArray().Where(objective => objective.IsTalk).Select(objective => (NpcId: objective.Target, objective.MapId)))
            .Where(place => place.NpcId > 0 && place.MapId > 0)
            .GroupBy(place => place.NpcId, place => place.MapId)
            .ToFrozenDictionary(places => places.Key, places => places.Distinct().ToArray());

        return maps.TryGetValue(npcId, out var found) ? found : [];
    }
}
