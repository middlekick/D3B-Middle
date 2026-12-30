using System.Collections.Immutable;

namespace D3B.Bot.Quests;

/// <summary>One thing the player did for a step he showed the bot (D705).</summary>
/// <param name="MapId">The map he stood on.</param>
/// <param name="NpcId">The NPC talked to; 0 for none.</param>
/// <param name="ElementId">The element used; 0 for none.</param>
/// <param name="ItemId">The object used; 0 for none. None of the three, coming to the map is what counted.</param>
/// <param name="Replies">The replies given to the NPC, in order.</param>
public sealed record QuestAct(long MapId, int NpcId, int ElementId, int ItemId, ImmutableArray<int> Replies)
{
    /// <summary>Tells whether an act is the same as another, its replies compared one by one.</summary>
    /// <param name="other">The other.</param>
    /// <returns>Whether it is.</returns>
    public bool Equals(QuestAct? other)
    {
        return other is not null && MapId == other.MapId && NpcId == other.NpcId && ElementId == other.ElementId && ItemId == other.ItemId && Replies.AsSpan().SequenceEqual(other.Replies.AsSpan());
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(MapId, NpcId, ElementId, ItemId, Replies.Length);
    }
}
