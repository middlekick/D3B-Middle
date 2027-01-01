using D3B.Bot.Quests;

namespace D3B.App.ViewModels.Dofus;

/// <summary>What quests take that the character does not hold (D812).</summary>
/// <param name="Needs">Every item they take, how many are missing and what these cost.</param>
/// <param name="Cost">What all of it costs, in kamas.</param>
/// <param name="Unpriced">How many missing items have no known price.</param>
/// <param name="Gathering">How long those gathered or dropped take to get oneself.</param>
/// <param name="Untimed">How many missing items are neither.</param>
internal sealed record DofusLacks(IReadOnlyList<(QuestNeed Need, long Missing, long Cost)> Needs, long Cost, int Unpriced, QuestSpan Gathering, int Untimed);
