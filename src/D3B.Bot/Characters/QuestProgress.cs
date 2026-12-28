using System.Collections.Immutable;
using D3B.Protocol.Game;

namespace D3B.Bot.Characters;

/// <summary>Where the character is in an active quest (D643).</summary>
/// <param name="StepId">The step it is at, by id in the client's tables; null when the server only named the quest, which asking its details fills.</param>
/// <param name="Objectives">The step's objectives still to be met, by id in the client's tables.</param>
public sealed record QuestProgress(int? StepId, ImmutableArray<int> Objectives)
{
    /// <summary>A quest the server only named.</summary>
    public static QuestProgress Unknown { get; } = new(null, []);

    /// <summary>Reads where the character is in a quest.</summary>
    /// <param name="quest">The quest as the server says it.</param>
    /// <returns>Its step and the objectives left; <see cref="Unknown"/> when the server lists none.</returns>
    public static QuestProgress Of(ActiveQuest quest)
    {
        ArgumentNullException.ThrowIfNull(quest);

        return quest.Step is { Objectives.Count: > 0 } step
            ? new QuestProgress(step.StepId, [.. step.Objectives.Where(objective => objective.Active).Select(objective => objective.ObjectiveId)])
            : Unknown;
    }
}
