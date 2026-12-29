namespace D3B.Bot.Smithmagic;

/// <summary>A smithmagic rune (D670).</summary>
/// <param name="ItemId">The rune's item id.</param>
/// <param name="EffectId">The effect it adds to.</param>
/// <param name="Points">How much it adds.</param>
/// <param name="Weight">What it weighs: its points, each at the effect's power rate.</param>
public readonly record struct Rune(int ItemId, int EffectId, int Points, double Weight);
