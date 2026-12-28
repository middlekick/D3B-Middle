namespace D3B.Engine.Tactics;

/// <summary>What a challenge asks of a turn that killed an enemy, as it ends (D633).</summary>
public enum TurnKills
{
    /// <summary>Nothing.</summary>
    Free,

    /// <summary>It killed two enemies, no fewer and no more: Deux pour le prix d'un.</summary>
    Two,

    /// <summary>It left no enemy alive: Doume, which lets the enemies die in one round.</summary>
    All,

    /// <summary>It ends on the cell one of them stood on: Conquérant.</summary>
    EndsOnOne,
}
