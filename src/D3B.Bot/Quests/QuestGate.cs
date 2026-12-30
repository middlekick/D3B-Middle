using System.Text.RegularExpressions;
using D3B.Bot.Localization;
using D3B.Data.Quests;
using D3B.Engine.Criteria;

namespace D3B.Bot.Quests;

/// <summary>What stands between a character and a quest it has not started (D648).</summary>
/// <param name="Access">Whether it may start it.</param>
public sealed partial record QuestGate(QuestAccess Access)
{
    /// <summary>Gets the quests to do first, in the order to do them; none unless it waits for some.</summary>
    public IReadOnlyList<int> First { get; init; } = [];

    /// <summary>Gets the quest that keeps it closed, which the bot cannot do or the character cannot start; 0 when another condition does.</summary>
    public int BlockedBy { get; init; }

    /// <summary>Gets the condition that keeps it closed, when no quest does.</summary>
    public CriterionCondition? Unmet { get; init; }

    /// <summary>Gets where it starts for this character: the NPC and the map its criterion allows; default for a notice, or one closed.</summary>
    public QuestStart Start { get; init; }

    /// <summary>Says why the quest does not start now, in words.</summary>
    /// <param name="quest">The quest.</param>
    /// <param name="quests">The pack's quests, for the name of the one it waits for.</param>
    /// <returns>The reason.</returns>
    public GameText Reason(in Quest quest, QuestCatalog quests)
    {
        ArgumentNullException.ThrowIfNull(quests);

        var name = GameTextValue.Named(quest.NameId);

        if (quests.TryGetQuest(First is [var first, ..] ? first : BlockedBy, out var other))
            return GameText.Of(QuestTexts.Text(First.Count > 0 ? "AsideWaits" : "AsideBlocked"), name, GameTextValue.Named(other.NameId));

        return Unmet switch
        {
            { Code: "PL", Value: { } level } => GameText.Of(QuestTexts.Text("AsideLevel"), name, GameTextValue.Number(level + 1)),
            { Code: "PG" } => GameText.Of(QuestTexts.Text("AsideClass"), name),
            { Code: var code } => GameText.Of(QuestTexts.Text(KeyOf(code + "=", "AsideCondition")), name),
            _ => GameText.Of(QuestTexts.Text("AsideCondition"), name),
        };
    }

    /// <summary>Says why a quest's NPC does not offer it, as far as its criterion tells: a season, a side to choose for good, an hour (D705).</summary>
    /// <param name="criterion">Its criterion.</param>
    /// <param name="otherwise">The reason when the criterion tells none.</param>
    /// <returns>The key of the reason among the module's texts.</returns>
    internal static string KeyOf(string criterion, string otherwise)
    {
        var codes = Codes().Matches(criterion).Select(code => code.Value).ToHashSet();

        return codes.Contains("Sc") ? "AsideSeason"
            : codes.Contains("Ps") || codes.Contains("Pr") ? "AsideSide"
            : codes.Contains("SH") || codes.Contains("DD") || codes.Contains("DH") || codes.Contains("DM") ? "AsideHour"
            : codes.Contains("PJ") ? "AsideJob"
            : codes.Contains("PO") ? "AsideObject"
            : otherwise;
    }

    [GeneratedRegex("[A-Z][A-Za-z](?=[=<>!~])")]
    private static partial Regex Codes();
}
