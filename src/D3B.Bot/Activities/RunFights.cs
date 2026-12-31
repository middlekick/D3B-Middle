using System.Collections.Immutable;
using D3B.Bot.Fights;
using D3B.Protocol.Game;

namespace D3B.Bot.Activities;

/// <summary>The fights a run's character fought while the run went on: how they ended, and what they gave it (D505).</summary>
/// <remarks>
/// Every fight that ended during the run counts, the AI's and the player's alike: the character's numbers are what judge a
/// profile. A death is the character's fighter dead as the fight ended, the rule <c>scripts/fights.cs --live</c> counts by
/// (D463), so that a fight won by the team may cost a death.
/// </remarks>
public sealed record RunFights
{
    /// <summary>Gets how many fights the character won.</summary>
    public int Won { get; init; }

    /// <summary>Gets how many fights the character lost.</summary>
    public int Lost { get; init; }

    /// <summary>Gets how many fights the character ended dead.</summary>
    public int Deaths { get; init; }

    /// <summary>Gets the experience the fights gave the character.</summary>
    public long Experience { get; init; }

    /// <summary>Gets the kamas the fights gave the character.</summary>
    public long Kamas { get; init; }

    /// <summary>Gets the items the fights gave the character, by item, with how many: the run's, whatever its activity plays or keeps of them (D697).</summary>
    public ImmutableDictionary<int, long> Items { get; init; } = ImmutableDictionary<int, long>.Empty;

    /// <summary>Gets how long the fights lasted, from their placement to their end, of those the bot saw begin.</summary>
    public TimeSpan Lasted { get; init; }

    /// <summary>Gets how many fights the bot saw begin, <see cref="Lasted"/>'s.</summary>
    public int Timed { get; init; }

    /// <summary>Gets how many of the character's turns the inactive client would have ended, which D3B withheld: the AI played them whole (D367, D769).</summary>
    public int TurnsHeld { get; init; }

    /// <summary>Gets how many of the character's turns the inactive client did end.</summary>
    public int TurnsLost { get; init; }

    /// <summary>Gets how long a fight lasts on average, or null before one did (D635).</summary>
    public TimeSpan? Average => Timed > 0 ? Lasted / Timed : null;

    /// <summary>Gets how many fights ended won or lost.</summary>
    public int Fought => Won + Lost;

    /// <summary>Counts one fight more.</summary>
    /// <param name="end">How the fight ended for the character.</param>
    /// <param name="died">Whether the character's fighter was dead as it ended.</param>
    /// <param name="lasted">How long it lasted, or null when the bot did not see it begin.</param>
    /// <returns>The fights, that one counted.</returns>
    public RunFights With(FightEnd end, bool died, TimeSpan? lasted = null)
    {
        ArgumentNullException.ThrowIfNull(end);

        return this with
        {
            Won = Won + (end.Outcome is FightOutcome.Won ? 1 : 0),
            Lost = Lost + (end.Outcome is FightOutcome.Lost ? 1 : 0),
            Deaths = Deaths + (died ? 1 : 0),
            Experience = Experience + end.Experience,
            Kamas = Kamas + end.Kamas,
            Items = Items.SetItems(end.Items.Select(pair => KeyValuePair.Create(pair.Key, pair.Value + Items.GetValueOrDefault(pair.Key)))),
            Lasted = Lasted + (lasted ?? TimeSpan.Zero),
            Timed = Timed + (lasted is null ? 0 : 1),
        };
    }
}
