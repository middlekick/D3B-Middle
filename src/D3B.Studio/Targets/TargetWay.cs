namespace D3B.Studio.Targets;

/// <summary>What brings a result asked for (D825).</summary>
public enum TargetWay
{
    /// <summary>A harvest: of the item, or of what the profession gathers.</summary>
    Harvest,

    /// <summary>Fights: against what drops the item, else wherever the character's level finds its own.</summary>
    Fight,

    /// <summary>A craft, out of what is held, gathered, or bought within the budget.</summary>
    Craft,

    /// <summary>The auction house, within the budget.</summary>
    Buy,

    /// <summary>A profile of the owner's, played until the result is there.</summary>
    Profile,
}
