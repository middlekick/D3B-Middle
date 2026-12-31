namespace D3B.App.ViewModels.Dofus;

/// <summary>Something the quests of a Dofus ask of the character: a level, a profession, a dungeon (D716).</summary>
/// <param name="Text">What it is.</param>
/// <param name="IsMet">Whether the character meets it.</param>
/// <param name="IsLacking">Whether it is known not to; neither for what the bot cannot tell.</param>
internal sealed record DofusAskViewModel(string Text, bool IsMet, bool IsLacking);
