using D3B.Bot.Activities;

namespace D3B.Storage.Runs;

/// <summary>A run of an activity, as D3B keeps it for the statistics: who ran it, when, and what it brought (D146).</summary>
public sealed class RunRecord
{
    /// <summary>Gets the run's identifier in the database.</summary>
    public int Id { get; init; }

    /// <summary>Gets the account of the character that ran it.</summary>
    public long AccountId { get; init; }

    /// <summary>Gets the character that ran it.</summary>
    public long CharacterId { get; init; }

    /// <summary>Gets or sets the character's name, as its bot last saw it.</summary>
    public string CharacterName { get; set; } = "";

    /// <summary>Gets or sets the game server the character plays on, whose prices are its loot's; <see langword="null"/> while it is not known (D736).</summary>
    public int? ServerId { get; set; }

    /// <summary>Gets the name the activity was started under, such as its profile's, if its starter gave one.</summary>
    public string? Title { get; init; }

    /// <summary>Gets the activity's name.</summary>
    public string Activity { get; init; } = "";

    /// <summary>Gets or sets the sub-area the run spent the most time in, once it is known (D654).</summary>
    public int? SubAreaId { get; set; }

    /// <summary>Gets when the run began.</summary>
    public DateTimeOffset StartedAt { get; init; }

    /// <summary>Gets or sets when the run was last written: its end once over.</summary>
    public DateTimeOffset LastAt { get; set; }

    /// <summary>Gets or sets when the run ended, once it is over.</summary>
    public DateTimeOffset? EndedAt { get; set; }

    /// <summary>Gets when the run ended, or was last seen going on.</summary>
    public DateTimeOffset StoppedAt => (EndedAt ?? LastAt) is var stopped && stopped > StartedAt ? stopped : StartedAt;

    /// <summary>Gets or sets how the run ended, once it is over.</summary>
    public ActivityOutcome? Outcome { get; set; }

    /// <summary>Gets or sets why the run ended, then what it warned of last, such as the quests it left aside (D673).</summary>
    public List<RunReason> Reasons { get; set; } = [];

    /// <summary>Gets or sets the items the run brought, by item.</summary>
    public Dictionary<int, long> Items { get; set; } = [];

    /// <summary>Gets or sets what each of its items was worth as it ended, an item of no known price left out; <see langword="null"/> for a run kept before D737.</summary>
    public Dictionary<int, long>? Prices { get; set; }

    /// <summary>Gets or sets whether <see cref="Prices"/> were found again after, from the averages kept of its day (D737).</summary>
    public bool ArePricesRebuilt { get; set; }

    /// <summary>Gets or sets what it had brought as each hour began, the earliest first (D738).</summary>
    public List<RunMark> Marks { get; set; } = [];

    /// <summary>Gets whether its fights' items went unrecorded, as those of most runs before D697: it says nothing of what its place brings.</summary>
    /// <remarks>Five fights won without one item do not happen where one farms; a shorter run counts for little either way.</remarks>
    public bool IsLootUnknown => Items.Count is 0 && FightsWon >= 5;

    /// <summary>Gets or sets the professions the character gained experience in.</summary>
    public List<RunJob> Jobs { get; set; } = [];

    /// <summary>Gets or sets how many times the run banked.</summary>
    public int Banks { get; set; }

    /// <summary>Gets or sets how many fights against a resource's protector cut it (D144).</summary>
    public int Protectors { get; set; }

    /// <summary>Gets or sets how many aggressions cut it (D144).</summary>
    public int Aggressions { get; set; }

    /// <summary>Gets or sets how many fights the character won while it ran (D505).</summary>
    public int FightsWon { get; set; }

    /// <summary>Gets or sets how many fights the character lost while it ran (D505).</summary>
    public int FightsLost { get; set; }

    /// <summary>Gets or sets how many fights the character ended dead while it ran (D505).</summary>
    public int Deaths { get; set; }

    /// <summary>Gets or sets the experience the fights gave the character while it ran (D505).</summary>
    public long Experience { get; set; }

    /// <summary>Gets or sets the kamas the fights gave the character while it ran (D505).</summary>
    public long Kamas { get; set; }

    /// <summary>Gets or sets the kamas received beside them while it ran: quests and rewards (D742).</summary>
    public long Received { get; set; }

    /// <summary>Gets or sets what playing cost while it ran: taxes, travels, what NPCs asked (D742).</summary>
    public long Costs { get; set; }

    /// <summary>Gets the kamas it brought, its costs taken off; what its loot is worth comes beside.</summary>
    public long Net => Kamas + Received - Costs;

    /// <summary>Gets or sets who led the group it was played in, itself for the leader; <see langword="null"/> alone (D743).</summary>
    public long? LeaderId { get; set; }

    /// <summary>Gets or sets the seconds each <see cref="RunPhase"/> took, by its number: none for a run kept before D778.</summary>
    public Dictionary<int, long> Times { get; set; } = [];

    /// <summary>Gets the settings the run began with, as JSON: none for a run kept before D778, or for an activity without settings.</summary>
    public string? Settings { get; init; }

    /// <summary>Gets a phase's share of the run's time, from 0 to 1.</summary>
    /// <param name="phase">The phase.</param>
    /// <returns>The share, or <see langword="null"/> when the run did not count its time.</returns>
    public double? ShareOf(RunPhase phase)
    {
        return Times.Values.Sum() is > 0 and var total ? Times.GetValueOrDefault((int)phase) / (double)total : null;
    }
}
