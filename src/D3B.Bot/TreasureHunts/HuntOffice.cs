using System.Collections.Immutable;

namespace D3B.Bot.TreasureHunts;

/// <summary>Where a character takes a hunt: the Treasure Chest, and the NPC beside it whose daily quest opens it (D661).</summary>
/// <param name="MapId">The map.</param>
/// <param name="ElementId">The element a hunt is taken from.</param>
/// <param name="SkillId">Its skill.</param>
/// <param name="NpcId">The NPC.</param>
/// <param name="Replies">The replies that start the quest.</param>
internal sealed record HuntOffice(long MapId, int ElementId, int SkillId, int NpcId, ImmutableArray<int> Replies)
{
    /// <summary>Gets the one of the hunt captured on 2026-12-29, client 3.8.4.9: the chest offered no use before the quest 2539 started.</summary>
    public static HuntOffice Measured { get; } = new(128_452_097, 484_993, 184, 2_345, [82_198, 82_197, 82_196]);
}
