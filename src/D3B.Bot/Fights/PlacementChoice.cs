using D3B.Engine.Tactics;

namespace D3B.Bot.Fights;

/// <summary>Where a profile places the character, and its companion, as the fights the AI plays start (D699).</summary>
public enum PlacementChoice
{
    /// <summary>As the host's settings say (<see cref="FightConduct.Placement"/>).</summary>
    Settings,

    /// <summary>As <see cref="PlacementRule.Judged"/>.</summary>
    Judged,

    /// <summary>As <see cref="PlacementRule.NearestEnemies"/>.</summary>
    NearestEnemies,

    /// <summary>As <see cref="PlacementRule.FurthestFromEnemies"/>.</summary>
    FurthestFromEnemies,
}
