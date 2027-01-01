using System.Collections.Immutable;
using D3B.Bot.Characters;
using D3B.Bot.Dungeons;
using D3B.Storage.Runs;

namespace D3B.Storage.Dungeons;

/// <summary>A try at a dungeon, as the database keeps it (D774).</summary>
public sealed class KeptDungeonPass
{
    /// <summary>Gets the try's own id.</summary>
    public Guid Id { get; init; }

    /// <summary>Gets the account.</summary>
    public long AccountId { get; init; }

    /// <summary>Gets the character.</summary>
    public long CharacterId { get; init; }

    /// <summary>Gets the server.</summary>
    public int ServerId { get; init; }

    /// <summary>Gets the dungeon.</summary>
    public int DungeonId { get; init; }

    /// <summary>Gets when it began.</summary>
    public DateTimeOffset StartedAt { get; init; }

    /// <summary>Gets when it was last seen going on, or ended.</summary>
    public DateTimeOffset LastAt { get; init; }

    /// <summary>Gets how it ended.</summary>
    public DungeonPassEnd End { get; init; }

    /// <summary>Gets whether its beginning was seen.</summary>
    public bool IsWhole { get; init; }

    /// <summary>Gets the rooms won.</summary>
    public int Won { get; init; }

    /// <summary>Gets the rooms the dungeon has.</summary>
    public int Rooms { get; init; }

    /// <summary>Gets the map it stopped on.</summary>
    public long? StoppedOn { get; init; }

    /// <summary>Gets the journeys between two rooms that failed.</summary>
    public int Detours { get; init; }

    /// <summary>Gets the fights played.</summary>
    public int Fights { get; init; }

    /// <summary>Gets the kamas the fights gave.</summary>
    public long Kamas { get; init; }

    /// <summary>Gets the experience the fights gave.</summary>
    public long Experience { get; init; }

    /// <summary>Gets what the fights gave, by item.</summary>
    public Dictionary<int, long> Items { get; init; } = [];

    /// <summary>Gets the keys and stones it took, by item.</summary>
    public Dictionary<int, long> Spent { get; init; } = [];

    /// <summary>Gets the souls captured, by monster.</summary>
    public Dictionary<int, long> Souls { get; init; } = [];

    /// <summary>Gets the items those souls are held in.</summary>
    public List<int> SoulItems { get; init; } = [];

    /// <summary>Gets the achievements finished meanwhile.</summary>
    public int Achievements { get; init; }

    /// <summary>Gets how many characters played it.</summary>
    public int Party { get; init; }

    /// <summary>Gets why it stopped.</summary>
    public RunReason? Reason { get; init; }

    /// <summary>Keeps a try.</summary>
    /// <param name="pass">The try.</param>
    /// <returns>What the database holds of it.</returns>
    public static KeptDungeonPass Of(DungeonPass pass)
    {
        ArgumentNullException.ThrowIfNull(pass);

        return new KeptDungeonPass
        {
            Id = pass.Id,
            AccountId = pass.Character.AccountId,
            CharacterId = pass.Character.CharacterId,
            ServerId = pass.ServerId,
            DungeonId = pass.DungeonId,
            StartedAt = pass.StartedAt,
            LastAt = pass.LastAt,
            End = pass.End,
            IsWhole = pass.IsWhole,
            Won = pass.Won,
            Rooms = pass.Rooms,
            StoppedOn = pass.StoppedOn,
            Detours = pass.Detours,
            Fights = pass.Fights,
            Kamas = pass.Kamas,
            Experience = pass.Experience,
            Items = new(pass.Items),
            Spent = new(pass.Spent),
            Souls = new(pass.Souls),
            SoulItems = [.. pass.SoulItems],
            Achievements = pass.Achievements,
            Party = pass.Party,
            Reason = pass.Reason is { } reason ? RunReason.Of(reason) : null,
        };
    }

    /// <summary>Reads the try back.</summary>
    /// <returns>The try.</returns>
    public DungeonPass ToPass()
    {
        return new DungeonPass(Id, new CharacterKey(AccountId, CharacterId), ServerId, DungeonId, StartedAt)
        {
            LastAt = LastAt,
            End = End,
            IsWhole = IsWhole,
            Won = Won,
            Rooms = Rooms,
            StoppedOn = StoppedOn,
            Detours = Detours,
            Fights = Fights,
            Kamas = Kamas,
            Experience = Experience,
            Items = Items.ToImmutableDictionary(),
            Spent = Spent.ToImmutableDictionary(),
            Souls = Souls.ToImmutableDictionary(),
            SoulItems = [.. SoulItems],
            Achievements = Achievements,
            Party = Party,
            Reason = Reason?.Text,
        };
    }
}
