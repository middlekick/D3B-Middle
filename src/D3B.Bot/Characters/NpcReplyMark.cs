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
}
