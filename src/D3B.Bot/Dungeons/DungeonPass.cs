using System.Collections.Immutable;
using D3B.Bot.Characters;
using D3B.Bot.Localization;

namespace D3B.Bot.Dungeons;

/// <summary>One try at a dungeon, from its door to its exit or to what stopped it (D774).</summary>
/// <param name="Id">The try's own id.</param>
/// <param name="Character">The character that played it.</param>
/// <param name="ServerId">Its server.</param>
/// <param name="DungeonId">The dungeon.</param>
/// <param name="StartedAt">When it began.</param>
public sealed record DungeonPass(Guid Id, CharacterKey Character, int ServerId, int DungeonId, DateTimeOffset StartedAt)
{
    /// <summary>Gets when it was last seen going on, or ended.</summary>
    public DateTimeOffset LastAt { get; init; } = StartedAt;

    /// <summary>Gets how it ended.</summary>
    public DungeonPassEnd End { get; init; }

    /// <summary>Gets whether D3B saw it begin at the door: what it cost and how long it lasted are unknown otherwise.</summary>
    public bool IsWhole { get; init; }

    /// <summary>Gets the rooms won.</summary>
    public int Won { get; init; }

    /// <summary>Gets the rooms the dungeon has.</summary>
    public int Rooms { get; init; }

    /// <summary>Gets the map it stopped on, for one that was not gone through.</summary>
    public long? StoppedOn { get; init; }

    /// <summary>Gets the journeys between two rooms that failed, tried again or not.</summary>
    public int Detours { get; init; }

    /// <summary>Gets the fights played.</summary>
    public int Fights { get; init; }

    /// <summary>Gets the kamas the fights gave.</summary>
    public long Kamas { get; init; }

    /// <summary>Gets the experience the fights gave.</summary>
    public long Experience { get; init; }

    /// <summary>Gets what the fights gave, by item.</summary>
    public ImmutableDictionary<int, long> Items { get; init; } = ImmutableDictionary<int, long>.Empty;

    /// <summary>Gets the keys and the soul stones it took, by item.</summary>
    public ImmutableDictionary<int, long> Spent { get; init; } = ImmutableDictionary<int, long>.Empty;

    /// <summary>Gets the souls captured, by monster.</summary>
    public ImmutableDictionary<int, long> Souls { get; init; } = ImmutableDictionary<int, long>.Empty;

    /// <summary>Gets the items those souls are held in.</summary>
    public ImmutableArray<int> SoulItems { get; init; } = [];

    /// <summary>Gets the achievements finished meanwhile.</summary>
    public int Achievements { get; init; }

    /// <summary>Gets how many characters played it, the group's included.</summary>
    public int Party { get; init; } = 1;

    /// <summary>Gets why it stopped, for one that was not gone through.</summary>
    public GameText? Reason { get; init; }

    /// <summary>Gets how long it lasted; <see langword="null"/> when its beginning was not seen or it did not end.</summary>
    public TimeSpan? Lasted => IsWhole && End is not (DungeonPassEnd.Open or DungeonPassEnd.Door) ? LastAt - StartedAt : null;

    /// <summary>Gets whether it was lost in the dungeon's last room, the boss's.</summary>
    public bool IsLostToBoss => End is DungeonPassEnd.Lost && Rooms > 0 && Won >= Rooms - 1;
}
