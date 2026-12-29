using D3B.Protocol.Game;

namespace D3B.Bot.Characters;

/// <summary>A step of a treasure hunt's stage (D658).</summary>
/// <param name="Kind">What is to be found.</param>
/// <param name="Direction">Where to walk from the flag before: 0 east, 2 south, 4 west, 6 north.</param>
/// <param name="Target">The clue's id, or the Phorreur's as an NPC; 0 for the chest.</param>
public sealed record HuntStep(HuntStepKind Kind, int Direction, int Target)
{
    /// <summary>Reads a step the server says.</summary>
    /// <param name="step">The server's step.</param>
    /// <returns>The step.</returns>
    public static HuntStep Of(TreasureHuntStep step)
    {
        ArgumentNullException.ThrowIfNull(step);

        return step.KindCase switch
        {
            TreasureHuntStep.KindOneofCase.Clue => new HuntStep(HuntStepKind.Clue, (int)step.Clue.Direction, step.Clue.ClueId),
            TreasureHuntStep.KindOneofCase.Phorreur => new HuntStep(HuntStepKind.Phorreur, (int)step.Phorreur.Direction, step.Phorreur.NpcId),
            TreasureHuntStep.KindOneofCase.Fight => new HuntStep(HuntStepKind.Chest, 0, 0),
            _ => new HuntStep(HuntStepKind.Unknown, 0, 0),
        };
    }
}
