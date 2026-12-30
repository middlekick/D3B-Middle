namespace D3B.Engine.Fights;

/// <summary>The blows a buff waits for, as the pack's triggers name them (D692): any of those named sets it off.</summary>
[Flags]
public enum BlowTriggers
{
    /// <summary>No blow the engine foresees.</summary>
    None = 0,

    /// <summary>Any damage: <c>D</c>, <c>DV</c>.</summary>
    Any = 1,

    /// <summary>Damage from beside the fighter: <c>DM</c>.</summary>
    Melee = 2,

    /// <summary>Damage from further away: <c>DR</c>.</summary>
    Distance = 4,

    /// <summary>A weapon's blow: <c>DCAC</c>.</summary>
    Weapon = 8,

    /// <summary>A spell's damage: <c>DS</c>.</summary>
    Spell = 16,

    /// <summary>Neutral damage: <c>DN</c>.</summary>
    Neutral = 32,

    /// <summary>Earth damage: <c>DE</c>.</summary>
    Earth = 64,

    /// <summary>Fire damage: <c>DF</c>.</summary>
    Fire = 128,

    /// <summary>Water damage: <c>DW</c>.</summary>
    Water = 256,

    /// <summary>Air damage: <c>DA</c>.</summary>
    Air = 512,

    /// <summary>Damage from the other side: <c>DBE</c>.</summary>
    FromEnemy = 1024,

    /// <summary>Damage from its own side: <c>DBA</c>.</summary>
    FromAlly = 2048,

    /// <summary>A summon's damage: <c>DI</c>.</summary>
    FromSummon = 4096,

    /// <summary>A push's damage: <c>PD</c>.</summary>
    Pushed = 8192,
}
