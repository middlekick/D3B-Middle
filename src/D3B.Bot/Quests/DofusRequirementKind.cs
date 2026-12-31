namespace D3B.Bot.Quests;

/// <summary>What the quests of a Dofus ask of a character besides other quests (D717).</summary>
public enum DofusRequirementKind
{
    /// <summary>A level.</summary>
    Level,

    /// <summary>A profession at a level.</summary>
    Job,

    /// <summary>A side chosen, Bonta's or Brâkmar's: the game's data do not tell which the character has.</summary>
    Side,

    /// <summary>An item held, another Dofus for some.</summary>
    Item,

    /// <summary>A subscription.</summary>
    Subscription,

    /// <summary>Something else, that the bot does not explain.</summary>
    Other,
}
