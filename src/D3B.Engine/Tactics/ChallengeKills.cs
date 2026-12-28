namespace D3B.Engine.Tactics;

/// <summary>Which enemies a challenge lets the fighter playing kill (D497).</summary>
public enum ChallengeKills
{
    /// <summary>Any.</summary>
    Free,

    /// <summary>None but the target while it lives: Premier.</summary>
    TargetFirst,

    /// <summary>The target only once it is the last enemy alive: Dernier.</summary>
    TargetLast,

    /// <summary>The target alone, and none once it is dead until the server names the next: Tueur à gages.</summary>
    TargetOnly,

    /// <summary>The lowest level of the enemies alive first: Cruel.</summary>
    LowestLevelFirst,

    /// <summary>The highest level of the enemies alive first: Ordonné.</summary>
    HighestLevelFirst,

    /// <summary>None but an enemy beside a wall, a hole or the map's edge: J'en ai fait un pin's (D633).</summary>
    BesideAnObstacle,

    /// <summary>None unless another ally stands behind the enemy, as far as the fighter playing stands before it: Miroir (D633).</summary>
    BeforeAnAlly,

    /// <summary>None unless no ally is of a lower level than the fighter playing: Les petits d'abord (D633).</summary>
    ByTheLowestLevel,

    /// <summary>Those the weapon's blow kills alone: Barbare (D633).</summary>
    ByTheWeapon,

    /// <summary>None by a cast's own blows, those of poisons, pushes, marks and summons left: Mains propres (D633).</summary>
    ByNoBlow,

    /// <summary>As many as leave one for each ally that killed none yet: Partage (D633).</summary>
    LeavingAlliesTheirs,
}
