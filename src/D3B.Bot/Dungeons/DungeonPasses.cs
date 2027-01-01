using System.Collections.Immutable;
using D3B.Bot.Characters;

namespace D3B.Bot.Dungeons;

/// <summary>The tries at the dungeons, of every character (D774).</summary>
public sealed class DungeonPasses
{
    /// <summary>How long a try left open may be taken up again: the character still in a room after a stop or a restart.</summary>
    public static readonly TimeSpan Resumed = TimeSpan.FromHours(2);

    private ImmutableDictionary<Guid, DungeonPass> _passes = ImmutableDictionary<Guid, DungeonPass>.Empty;

    /// <summary>Gets the tries; the same object as long as none changes.</summary>
    public ImmutableDictionary<Guid, DungeonPass> All => Volatile.Read(ref _passes);

    /// <summary>Raised as a try begins, goes on or ends.</summary>
    public event Action<DungeonPass>? Noted;

    /// <summary>Tells the way through a dungeon from the tries at it: the measure alone, never a guess (D775).</summary>
    /// <param name="passes">The tries at one dungeon.</param>
    /// <returns>The way.</returns>
    public static DungeonRoute RouteOf(IEnumerable<DungeonPass> passes)
    {
        ArgumentNullException.ThrowIfNull(passes);

        // A lost fight says nothing of the way. The last word counts: a dungeon D3B learnt to go through is no longer stuck.
        return passes.Where(pass => pass.End is DungeonPassEnd.Done or DungeonPassEnd.Rooms or DungeonPassEnd.Door).MaxBy(pass => pass.LastAt) switch
        {
            null => DungeonRoute.Unknown,
            { End: not DungeonPassEnd.Done } => DungeonRoute.Stuck,
            { Detours: > 0 } => DungeonRoute.Detour,

            // Taken up midway, the rooms before were not seen.
            { IsWhole: false } => DungeonRoute.Unknown,
            _ => DungeonRoute.Simple,
        };
    }

    /// <summary>Notes a try, new or gone on.</summary>
    /// <param name="pass">The try.</param>
    public void Note(DungeonPass pass)
    {
        Remember(pass);
        Noted?.Invoke(pass);
    }

    /// <summary>Holds a try kept from an earlier run.</summary>
    /// <param name="pass">The try.</param>
    public void Remember(DungeonPass pass)
    {
        ArgumentNullException.ThrowIfNull(pass);
        ImmutableInterlocked.AddOrUpdate(ref _passes, pass.Id, pass, (_, _) => pass);
    }

    /// <summary>Finds the try a character found in a dungeon's room goes on with.</summary>
    /// <param name="character">The character.</param>
    /// <param name="dungeonId">The dungeon.</param>
    /// <param name="now">The time.</param>
    /// <returns>Its last try there, stopped before its end not long ago; <see langword="null"/> without one.</returns>
    public DungeonPass? LeftOpen(CharacterKey character, int dungeonId, DateTimeOffset now)
    {
        var last = All.Values.Where(pass => pass.Character == character).MaxBy(pass => pass.LastAt);

        return last is { End: DungeonPassEnd.Open or DungeonPassEnd.Rooms } && last.DungeonId == dungeonId && now - last.LastAt <= Resumed ? last : null;
    }
}
