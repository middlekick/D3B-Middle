namespace D3B.Bot.Fights;

/// <summary>Which of a fight's challenges the AI plays for, which a profile sets for every fight the AI plays (D466).</summary>
/// <remarks>Whatever the profile, the AI plays for none in a fight it judged too risky, and leaves one that costs a turn more than it pays.</remarks>
public enum ChallengePlay
{
    /// <summary>None: the AI plays as if the fight had no challenge.</summary>
    None,

    /// <summary>The owner's list, which a turn keeps (D466, D497): the owner's choice of default.</summary>
    Easy,

    /// <summary>The easy ones and those that hang on where a kill is made or on what the allies did (D633).</summary>
    Medium,

    /// <summary>All the AI knows how to keep, those that make most turns wait among them (D633).</summary>
    Hard,

    /// <summary>Those the profile lists alone, whatever their level (D638).</summary>
    Chosen,
}
