using D3B.Bot.Auctions;
using D3B.Bot.Fights;
using D3B.Data.Quests;

namespace D3B.Bot.Quests;

/// <summary>What a profile of the quests' activity chooses (D645).</summary>
public sealed class QuestSettings : PurchaseSettings
{
    /// <summary>Gets or sets which quests are done.</summary>
    public QuestMode Mode { get; set; } = QuestMode.Chosen;

    /// <summary>Gets or sets the categories whose quests are done, when <see cref="Mode"/> is <see cref="QuestMode.Chosen"/>.</summary>
    public IReadOnlyList<int> Categories { get; set; } = [];

    /// <summary>Gets or sets the quests done beside them, when <see cref="Mode"/> is <see cref="QuestMode.Chosen"/>; the only notices taken, when it is <see cref="QuestMode.Wanted"/>, or none for all.</summary>
    public IReadOnlyList<int> Quests { get; set; } = [];

    /// <summary>Gets or sets whether new quests are started, rather than only those the character has already.</summary>
    public bool StartNew { get; set; } = true;

    /// <summary>Gets or sets whether the quests with a step that has no lead at all are started too: the bot stops there and asks for help (D662).</summary>
    /// <remarks>Named anew in Test 14: the value kept by older profiles, on by default, left their quests half done.</remarks>
    public bool StartUnled { get; set; }

    /// <summary>Gets or sets what is done once a quest taken cannot go on without the player (D662).</summary>
    public QuestBlocking WhenBlocked { get; set; } = QuestBlocking.Wait;

    /// <summary>Gets or sets how many quests taken may be blocked for another to be started, when <see cref="WhenBlocked"/> is <see cref="QuestBlocking.Next"/>.</summary>
    public int MostBlocked { get; set; } = 1;

    /// <summary>Gets or sets whether the guide's pages are read for the steps the game's tables do not place (D663).</summary>
    public bool UseGuide { get; set; } = true;

    /// <summary>Gets or sets whether the notices chosen of a board are taken in one visit, rather than one at a time (D665).</summary>
    public bool TakeTogether { get; set; }

    /// <summary>Gets or sets how many minutes a monster is hunted without being found before its quest is set aside.</summary>
    /// <remarks>Groups come back within minutes, measured; a notice's monster may take longer.</remarks>
    public int HuntMinutes { get; set; } = 45;

    /// <summary>Gets or sets the highest level of a quest.</summary>
    public int MostLevel { get; set; } = 200;

    /// <summary>Gets or sets how many levels above the character's a quest may be.</summary>
    public int LevelsAbove { get; set; }

    /// <summary>Gets or sets whether the items a quest asks for are taken from the bank.</summary>
    public bool UseBank { get; set; } = true;

    /// <summary>Gets or sets whether the character heals before a fight.</summary>
    public bool Heal { get; set; } = true;

    /// <summary>Gets or sets the share of its life the character heals under.</summary>
    public int HealBelow { get; set; } = 70;

    /// <summary>Gets or sets the food it eats; none, what the pack says heals.</summary>
    public IReadOnlyList<int> Food { get; set; } = [];

    /// <summary>Gets or sets the challenges the fights play for.</summary>
    public ChallengePlay Challenges { get; set; } = ChallengePlay.Easy;

    /// <summary>Gets or sets the challenges played for when <see cref="Challenges"/> is <see cref="ChallengePlay.Chosen"/> (D638).</summary>
    public IReadOnlyList<int> ChosenChallenges { get; set; } = [];

    /// <summary>Gets or sets where the character and its companion stand as a fight starts; as the host's settings say unless the profile says otherwise (D699).</summary>
    public PlacementChoice Placement { get; set; }

    /// <summary>Gets or sets whether the fights leave the enemies' summons for last (D634).</summary>
    public bool IgnoreSummons { get; set; }

    /// <summary>Gets or sets whether the bot harvests and crafts what a step asks for, and the ingredients of it (D705).</summary>
    public bool Supply { get; set; } = true;

    /// <summary>Gets or sets whether the journeys take the zaaps.</summary>
    public bool UseZaaps { get; set; } = true;

    /// <summary>Tells whether a quest is among those the profile does, its level aside.</summary>
    /// <param name="quest">The quest.</param>
    /// <returns>Whether it is.</returns>
    public bool Includes(in Quest quest)
    {
        return Mode switch
        {
            QuestMode.Wanted => quest.CategoryId is QuestCategory.Wanted && (Quests.Count is 0 || Quests.Contains(quest.Id)),
            QuestMode.Almanax => quest.CategoryId is QuestCategory.Almanax,
            _ => Quests.Contains(quest.Id) || Categories.Contains(quest.CategoryId),
        };
    }
}
