using System.Collections.Frozen;
using System.Collections.Immutable;

namespace D3B.Bot.Characters;

/// <summary>What the server says it does when a reply is chosen (D643).</summary>
/// <param name="ReplyId">The reply, by id in the client's tables.</param>
/// <param name="Type">What it does: <see cref="StartsQuest"/>, <see cref="MeetsObjectives"/>, <see cref="FinishesStep"/>, or another the bot does not read.</param>
/// <param name="Ids">What it is about: quests, objectives or steps, by id in the client's tables.</param>
public sealed record NpcReplyMark(int ReplyId, int Type, ImmutableArray<int> Ids)
{
    /// <summary>The reply meets objectives of an active quest.</summary>
    public const int MeetsObjectives = 30;

    /// <summary>The reply finishes a step of an active quest.</summary>
    public const int FinishesStep = 31;

    /// <summary>The reply starts a quest.</summary>
    public const int StartsQuest = 34;

    /// <summary>The reply starts a fight at once (D678).</summary>
    public const int StartsFight = 905;

    /// <summary>Gets the types that take or give nothing the player would miss: an object given to the bags, an actor shown or taken away, another NPC who goes on talking (D678).</summary>
    public static FrozenSet<int> Harmless { get; } = [193, 239, 350, 351, 630, 1150, 2192, 2892, 3003, 3007, 3010];

    /// <summary>Gets the types that move the character to another map, a quest's own room for one (D678).</summary>
    public static FrozenSet<int> Moves { get; } = [2, 777, 1052];
}
