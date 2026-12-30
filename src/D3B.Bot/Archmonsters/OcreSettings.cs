using D3B.Bot.Auctions;
using D3B.Bot.Fights;

namespace D3B.Bot.Archmonsters;

/// <summary>What a profile of the activity gathers souls for "L'éternelle moisson" with (D710).</summary>
public sealed class OcreSettings : PurchaseSettings
{
    /// <summary>Gets or sets which souls the activity goes for.</summary>
    public OcreSouls Souls { get; set; }

    /// <summary>Gets or sets the archmonsters sought, whatever the quest asks for; none for all those it still lacks.</summary>
    public IReadOnlyList<int> Monsters { get; set; } = [];

    /// <summary>Gets or sets how many souls of each archmonster chosen the run captures.</summary>
    public int Copies { get; set; } = 1;

    /// <summary>Gets or sets whether an archmonster already held is captured too when one is met, to sell its soul.</summary>
    public bool Duplicates { get; set; }

    /// <summary>Gets or sets after how many minutes the run ends; 0 for never.</summary>
    public int Minutes { get; set; }

    /// <summary>Gets or sets how many levels above the character's a group's highest monster may be.</summary>
    public int LevelsAbove { get; set; } = 20;

    /// <summary>Gets or sets how many monsters a group may count at most.</summary>
    public int MostMonsters { get; set; } = 8;

    /// <summary>Gets or sets how many times a dungeon is gone through for a soul that did not come, or lost, before it is left.</summary>
    public int DungeonTries { get; set; } = 2;

    /// <summary>Gets or sets whether the stones and keys the bags lack are taken from the bank.</summary>
    public bool UseBank { get; set; } = true;

    /// <summary>Gets or sets how many soul stones are taken or bought at a time.</summary>
    public int Stones { get; set; } = 3;

    /// <summary>Gets or sets which challenges the fights are played for.</summary>
    public ChallengePlay Challenges { get; set; }

    /// <summary>Gets or sets the challenges played for when they are chosen one by one.</summary>
    public IReadOnlyList<int> ChosenChallenges { get; set; } = [];

    /// <summary>Gets or sets where the character is placed as a fight begins.</summary>
    public PlacementChoice Placement { get; set; }

    /// <summary>Gets or sets whether the enemies' summons are left alone.</summary>
    public bool IgnoreSummons { get; set; }

    /// <summary>Gets or sets whether the character heals between fights.</summary>
    public bool Heal { get; set; } = true;

    /// <summary>Gets or sets the share of its life the character heals under, in percent.</summary>
    public int HealBelow { get; set; } = 70;

    /// <summary>Gets or sets the food eaten, the first first.</summary>
    public IReadOnlyList<int> Food { get; set; } = [];

    /// <summary>Gets or sets whether the journeys teleport.</summary>
    public bool UseZaaps { get; set; } = true;

    /// <summary>Gets or sets whether a failed run starts again.</summary>
    public bool RestartAfterFailure { get; set; } = true;
}
