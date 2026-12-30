using System.Collections.Immutable;

namespace D3B.Bot.Quests;

/// <summary>How an objective was met once, by the player or by a bot, which another character does again (D664).</summary>
/// <param name="ObjectiveId">The objective.</param>
/// <param name="MapId">The map it was met on.</param>
/// <param name="NpcId">The NPC talked to; 0 for none.</param>
/// <param name="ElementId">The element used; 0 for none. Neither, coming to the map met it.</param>
/// <param name="Replies">The replies given to the NPC, in order.</param>
public sealed record QuestLesson(int ObjectiveId, long MapId, int NpcId, int ElementId, ImmutableArray<int> Replies)
{
    /// <summary>Gets all the player did for it, in order, the last included; none when one thing alone was seen to meet it (D705).</summary>
    public ImmutableArray<QuestAct> Acts { get; init; } = [];

    /// <summary>Tells whether a lesson teaches the same as another.</summary>
    /// <param name="other">The other.</param>
    /// <returns>Whether it does: the replies are compared one by one, which an immutable array does not.</returns>
    public bool Equals(QuestLesson? other)
    {
        return other is not null && ObjectiveId == other.ObjectiveId && MapId == other.MapId && NpcId == other.NpcId && ElementId == other.ElementId && Replies.AsSpan().SequenceEqual(other.Replies.AsSpan())
            && Acts.AsSpan().SequenceEqual(other.Acts.AsSpan());
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(ObjectiveId, MapId, NpcId, ElementId, Replies.Length, Acts.Length);
    }
}
