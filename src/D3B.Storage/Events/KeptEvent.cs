using D3B.Bot.Characters;
using D3B.Storage.Runs;

namespace D3B.Storage.Events;

/// <summary>Something that happened to a character, kept 90 days: the notifications and the history of the errors are the same list (D759).</summary>
public sealed record KeptEvent
{
    /// <summary>Gets the event's identifier in the database.</summary>
    public int Id { get; init; }

    /// <summary>Gets what happened.</summary>
    public EventKind Kind { get; init; }

    /// <summary>Gets when it first happened.</summary>
    public DateTimeOffset At { get; init; }

    /// <summary>Gets when it last happened: the same thing again within a quarter of an hour is the same event.</summary>
    public DateTimeOffset LastAt { get; init; }

    /// <summary>Gets how many times it happened.</summary>
    public int Count { get; init; } = 1;

    /// <summary>Gets the character's account.</summary>
    public long AccountId { get; init; }

    /// <summary>Gets the character.</summary>
    public long CharacterId { get; init; }

    /// <summary>Gets the character's name then.</summary>
    public string Name { get; init; } = "";

    /// <summary>Gets the profile or the activity it played, if any.</summary>
    public string Activity { get; init; } = "";

    /// <summary>Gets why, when something says it.</summary>
    public RunReason? Reason { get; init; }

    /// <summary>Gets what the character was doing, when its activity said it (D770).</summary>
    public RunReason? Doing { get; init; }

    /// <summary>Gets how many times its run tried again by itself.</summary>
    public int Tries { get; init; }

    /// <summary>Gets whether trying again changes nothing until what the reason names is settled.</summary>
    public bool IsFinal { get; init; }

    /// <summary>Gets the level reached, for one gained.</summary>
    public int? Level { get; init; }

    /// <summary>Gets whether the player saw it.</summary>
    public bool IsRead { get; init; }

    /// <summary>Gets when it was settled, by the player or by what came next.</summary>
    public DateTimeOffset? SolvedAt { get; init; }

    /// <summary>Gets the character, by its account and id.</summary>
    public CharacterKey Character => new(AccountId, CharacterId);

    /// <summary>Gets whether it is a problem, which waits to be settled.</summary>
    public bool IsProblem => Kind is EventKind.Failed or EventKind.Full or EventKind.Disconnected or EventKind.ToSettle or EventKind.ToConfirm or EventKind.Cut or EventKind.GivenUp or EventKind.RunningOut;

    /// <summary>Gets whether it is a problem not settled yet.</summary>
    public bool IsOpen => IsProblem && SolvedAt is null;

    /// <summary>Tells whether another event has the same cause, whenever it happened.</summary>
    /// <param name="other">The other.</param>
    /// <returns>Whether it has.</returns>
    public bool IsLike(KeptEvent other)
    {
        ArgumentNullException.ThrowIfNull(other);

        return Kind == other.Kind && Character == other.Character && Activity == other.Activity && Level == other.Level
            && Reason?.Formats.GetValueOrDefault("en") == other.Reason?.Formats.GetValueOrDefault("en")
            && (Reason?.Values ?? []).SequenceEqual(other.Reason?.Values ?? []);
    }
}
