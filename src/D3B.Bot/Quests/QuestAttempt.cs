using D3B.Bot.Activities;
using D3B.Bot.Crafting;
using D3B.Bot.Fighting;

namespace D3B.Bot.Quests;

/// <summary>What the bot tried for one objective of a quest, or to start one, so that it tries nothing twice and gives up in the end (D645).</summary>
internal sealed class QuestAttempt
{
    /// <summary>Gets the quest.</summary>
    public int QuestId { get; }

    /// <summary>Gets the objective; 0 while the quest is being started.</summary>
    public int ObjectiveId { get; }

    /// <summary>Gets the maps gone through, or that no journey reached.</summary>
    public HashSet<long> Visited { get; } = [];

    /// <summary>Gets how many times each reply that does nothing but go on was given, by the question it answers; 0 for one only seen.</summary>
    public Dictionary<(int? MessageId, int ReplyId), int> Replies { get; } = [];

    /// <summary>Gets the NPCs of the current map talked to, by their actors.</summary>
    public HashSet<(long MapId, int ActorId)> Met { get; } = [];

    /// <summary>Gets the elements used.</summary>
    public HashSet<int> Used { get; } = [];

    /// <summary>Gets or sets the journeys failed in a row.</summary>
    public int FailedJourneys { get; set; }

    /// <summary>Gets or sets how many times its NPC was talked to.</summary>
    public int Talks { get; set; }

    /// <summary>Gets or sets how many times a reply the server marks for the objective was given and met nothing (D729).</summary>
    public int Vain { get; set; }

    /// <summary>Gets or sets the fights lost.</summary>
    public int Lost { get; set; }

    /// <summary>Gets or sets how many times a monster of the quest's own was attacked (D663).</summary>
    public int Attacks { get; set; }

    /// <summary>Gets or sets how many times the dungeon that holds its monster was gone through (D663).</summary>
    public int Runs { get; set; }

    /// <summary>Gets or sets where the guide leads; null until it is to be read.</summary>
    public IReadOnlyList<IReadOnlySet<long>>? Guided { get; set; }

    /// <summary>Gets or sets the guide's page, once read.</summary>
    public GuidePage? Page { get; set; }

    /// <summary>Gets or sets what the objective's words and the guide say of it; null until they are read (D677).</summary>
    public QuestLead? Lead { get; set; }

    /// <summary>Gets the maps whose elements are tried: the game's own for the objective and those its lead says, not the page's others.</summary>
    public HashSet<long> Sure { get; } = [];

    /// <summary>Gets or sets the map the character stood on as the objective began: its new NPCs are shown only to who comes in again (D678).</summary>
    public long? Origin { get; set; }

    /// <summary>Gets the maps the replies led to, the quest's own rooms.</summary>
    public HashSet<long> Rooms { get; } = [];

    /// <summary>Gets the questions each NPC asked, whose replies not given yet are worth talking to it again.</summary>
    public HashSet<(int NpcId, int? MessageId)> Questions { get; } = [];

    /// <summary>Gets how many times each NPC of a map was talked to.</summary>
    public Dictionary<(long MapId, int NpcId), int> TalksWith { get; } = [];

    /// <summary>Gets or sets whether the hunt its words ask for is over, with nothing met.</summary>
    public bool IsHunted { get; set; }

    /// <summary>Gets or sets how many journeys the guide led to.</summary>
    public int Journeys { get; set; }

    /// <summary>Gets or sets the NPCs the guide names.</summary>
    public IReadOnlySet<int> Named { get; set; } = new HashSet<int>();

    /// <summary>Gets or sets how the objective was met before, by the player or another character (D664).</summary>
    public QuestLesson? Lesson { get; set; }

    /// <summary>Gets or sets the hunt for its monster, once begun.</summary>
    public FightActivity? Hunt { get; set; }

    /// <summary>Gets or sets what the hunt is for: the items still missing, none for a monster to beat (D649).</summary>
    public IReadOnlyList<int> Sought { get; set; } = [];

    /// <summary>Gets or sets how many of the items sought the character held at the last step (D649).</summary>
    public int Gathered { get; set; }

    /// <summary>Gets the items the bank was asked for (D649).</summary>
    public HashSet<int> Fetched { get; } = [];

    /// <summary>Gets or sets what gets the item sought, or crafts it: from the bank, a harvest, a workshop or the auction house (D705).</summary>
    public CraftActivity? Supply { get; set; }

    /// <summary>Gets or sets the item <see cref="Supply"/> gets.</summary>
    public int SupplyItemId { get; set; }

    /// <summary>Gets the items got that way, or that nothing gives.</summary>
    public HashSet<int> Supplied { get; } = [];

    /// <summary>Gets or sets how many acts of the step the player showed were done again (D705).</summary>
    public int Replayed { get; set; }

    /// <summary>Gets the activity the attempt leads, if any.</summary>
    public BotActivity? Inner => Supply is { } supply ? supply : Hunt;

    /// <summary>Gets or sets when the hunt began, or last brought an item.</summary>
    public DateTimeOffset HuntSince { get; set; }

    /// <summary>Initializes a new instance of the <see cref="QuestAttempt"/> class.</summary>
    /// <param name="questId">The quest.</param>
    /// <param name="objectiveId">The objective; 0 while the quest is being started.</param>
    public QuestAttempt(int questId, int objectiveId)
    {
        QuestId = questId;
        ObjectiveId = objectiveId;
    }
}
