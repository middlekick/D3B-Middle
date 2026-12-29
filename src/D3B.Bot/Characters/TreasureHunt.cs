using System.Collections.Immutable;
using D3B.Protocol.Game;

namespace D3B.Bot.Characters;

/// <summary>The treasure hunt a character is on, as the server says it whole each time something of it changes (D658).</summary>
/// <param name="Type">Which kind of hunt.</param>
/// <param name="Stage">The stage under way, from 0.</param>
/// <param name="StageCount">How many stages the hunt has, the chest's included.</param>
/// <param name="FlagCount">How many flags the stage asks; 0 for the chest's.</param>
/// <param name="TriesLeft">How many tries are left.</param>
/// <param name="StartMapId">The map the stage starts from.</param>
/// <param name="Steps">The steps of the stage known so far, one more than its flags until it has them all.</param>
/// <param name="Flags">The maps flagged in the stage, in the order of its steps.</param>
public sealed record TreasureHunt(TreasureHuntType Type, int Stage, int StageCount, int FlagCount, int TriesLeft, long StartMapId, ImmutableArray<HuntStep> Steps, ImmutableArray<long> Flags)
{
    /// <summary>Gets whether every flag of the stage is put, so that it may be dug.</summary>
    public bool IsFlagged => Flags.Length >= FlagCount;

    /// <summary>Gets whether the stage under way is the chest's.</summary>
    public bool IsAtChest => FlagCount is 0;

    /// <summary>Gets the step to flag, or null when none is known.</summary>
    public HuntStep? Next => !IsFlagged && Flags.Length < Steps.Length ? Steps[Flags.Length] : null;

    /// <summary>Gets the map the next step starts from, which is also where the stage is dug: the last flag, else the stage's start.</summary>
    public long From => Flags.IsEmpty ? StartMapId : Flags[^1];

    /// <summary>Reads the hunt the server says.</summary>
    /// <param name="hunt">The server's message.</param>
    /// <returns>The hunt.</returns>
    public static TreasureHunt Of(TreasureHuntEvent hunt)
    {
        ArgumentNullException.ThrowIfNull(hunt);

        return new TreasureHunt(
            hunt.Type,
            hunt.Stage,
            hunt.StageCount,
            hunt.StepCount,
            hunt.TriesLeft,
            hunt.StartMapId,
            [.. hunt.Steps.Select(HuntStep.Of)],
            [.. hunt.Flags.Select(flag => flag.MapId)]);
    }
}
