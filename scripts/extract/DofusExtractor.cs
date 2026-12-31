using System.Globalization;
using System.Text.RegularExpressions;
using D3B.Data.Achievements;
using D3B.Data.Quests;
using D3B.Data.Texts;
using D3B.Scripts.Unity;

namespace D3B.Scripts.Extract;

/// <summary>Reads the Dofus, what gives each and the achievements that lead to it (D715).</summary>
/// <remarks>
/// <para>
/// Twenty-three are an achievement's reward, three a quest step's. The Ocre is the reward of "L'éternelle moisson", whose steps name no
/// reward. Four more have no source in the tables, and are kept without one; the other items of the type are props a quest shows, told
/// by a namesake that has a source or by a criterion that asks for a quest under way.
/// </para>
/// <para>The extraction fails when fewer than twenty have a source: the tables are then not what was measured.</para>
/// </remarks>
internal static partial class DofusExtractor
{
    private const int DofusType = 23;
    private const int OcreItemId = 7_754;
    private const int OcreQuestId = 439;
    private const int LeastSources = 20;

    // The effect under which an equipment names the spell that is its power.
    private const int PowerEffect = 1_175;

    private static readonly string[] _tables = ["items", "spells", "achievements", "achievementobjectives", "achievementrewards", "queststeps", "queststeprewards"];

    public static IReadOnlyList<string> Inputs(ClientInstall client)
    {
        return [.. _tables.Select(table => UnityDataTable.PathOf(client, table))];
    }

    public static DofusCatalog Read(ClientInstall client, IReadOnlySet<int> held, QuestCatalog quests)
    {
        var french = TextsExtractor.Open(client, TextLanguages.French);
        var texts = french.Texts.ToDictionary(text => text.Id, text => text.Offset);
        var (items, references) = UnityDataTable.ReadByIdWithReferences(client, "items");
        var dofus = items.Where(item => item.Integer("typeId") is DofusType).ToDictionary(item => (int)item.Integer("id"));
        var powers = UnityDataTable.ReadById(client, "spells").ToDictionary(spell => spell.Integer("id"), spell => (int)spell.Integer("descriptionId"));
        var steps = UnityDataTable.ReadById(client, "queststeps").ToList();
        var questOfStep = steps.ToDictionary(step => step.Integer("id"), step => (int)step.Integer("questId"));
        var byAchievement = new Dictionary<int, int>();
        var byQuest = new Dictionary<int, int> { [OcreItemId] = OcreQuestId };

        foreach (var reward in UnityDataTable.ReadById(client, "achievementrewards"))
        {
            foreach (var item in reward.Int32Array("itemsReward").Where(dofus.ContainsKey))
                byAchievement.TryAdd(item, (int)reward.Integer("achievementId"));
        }

        foreach (var reward in UnityDataTable.ReadById(client, "queststeprewards"))
        {
            foreach (var pair in reward.Items("itemsReward").Select(item => item.Int32Array("values")))
            {
                if (pair is [var item, ..] && dofus.ContainsKey(item) && questOfStep.TryGetValue(reward.Integer("stepId"), out var quest))
                    byQuest.TryAdd(item, quest);
            }
        }

        string NameOf(int id)
        {
            return texts.TryGetValue((int)dofus[id].Integer("nameId"), out var offset) ? french.TextAt(offset) : "";
        }

        bool IsGiven(int id)
        {
            return byAchievement.ContainsKey(id) || byQuest.ContainsKey(id);
        }

        var given = dofus.Keys.Where(IsGiven).Select(NameOf).ToHashSet();
        var others = dofus.Keys
            .Where(id => !IsGiven(id) && !given.Contains(NameOf(id)) && !dofus[id].String("criterions").Contains("Qa=", StringComparison.Ordinal))
            .GroupBy(NameOf)
            .Select(namesakes => namesakes.Max());

        int PowerOf(int id)
        {
            var spell = dofus[id].Items("possibleEffects").Select(effect => references[effect.Reference("rid")])
                .FirstOrDefault(effect => effect.Integer("actionId") is PowerEffect);

            return spell is not null && powers.TryGetValue(spell.Integer("diceNum"), out var text) && held.Contains(text) ? text : 0;
        }

        DofusSource[] sources =
        [
            .. dofus.Keys.Where(IsGiven).Concat(others).Order()
                .Select(id => new DofusSource(id, byAchievement.GetValueOrDefault(id), byAchievement.ContainsKey(id) ? 0 : byQuest.GetValueOrDefault(id), PowerOf(id))),
        ];

        if (sources.Count(source => source.IsKnown) < LeastSources)
            throw new InvalidDataException($"The client's tables give a source to {sources.Count(source => source.IsKnown):N0} Dofus only: they are not what the extractor measured.");

        var questOfObjective = steps
            .SelectMany(step => step.Int32Array("objectiveIds").Select(objective => (objective, Quest: (int)step.Integer("questId"))))
            .DistinctBy(objective => objective.objective)
            .ToDictionary(objective => objective.objective, objective => objective.Quest);

        // A quest may ask for an achievement too, before it starts.
        var asked = quests.Criteria.ToArray()
            .SelectMany(criterion => Conditions().Matches(criterion))
            .Where(condition => condition.Groups[1].Value is "OA=")
            .Select(condition => int.Parse(condition.Groups[2].Value, CultureInfo.InvariantCulture));
        var achievements = ReadAchievements(client, held, sources.Select(source => source.AchievementId).Concat(asked), questOfObjective);

        Console.WriteLine($"Dofus: {sources.Length:N0}, {sources.Count(source => source.IsKnown):N0} with a source, {achievements.Achievements.Length:N0} achievements and {achievements.Objectives.Length:N0} objectives on their way");

        return new DofusCatalog(sources, achievements);
    }

    // The achievements that give a Dofus, and those they ask for, down to the quests.
    private static AchievementCatalog ReadAchievements(ClientInstall client, IReadOnlySet<int> held, IEnumerable<int> asked, Dictionary<int, int> questOfObjective)
    {
        var records = UnityDataTable.ReadById(client, "achievements").ToDictionary(record => (int)record.Integer("id"));
        var criteria = UnityDataTable.ReadById(client, "achievementobjectives").ToDictionary(record => (int)record.Integer("id"));
        var found = new SortedDictionary<int, AchievementObjective[]>();
        var left = new Queue<int>(asked);

        while (left.TryDequeue(out var id))
        {
            if (found.ContainsKey(id) || !records.TryGetValue(id, out var record))
                continue;

            found[id] = [.. record.Int32Array("objectiveIds").Where(criteria.ContainsKey).SelectMany(objective => ObjectivesOf(criteria[objective], held, questOfObjective))];

            foreach (var objective in found[id])
            {
                if (objective.AchievementId > 0)
                    left.Enqueue(objective.AchievementId);
            }
        }

        var achievements = new List<Achievement>();
        var objectives = new List<AchievementObjective>();

        foreach (var (id, own) in found)
        {
            var nameId = (int)records[id].Integer("nameId");

            achievements.Add(new Achievement
            {
                Id = id,
                NameId = held.Contains(nameId) ? nameId : throw new InvalidDataException($"Achievement {id} names text {nameId}, which a language lacks."),
                CategoryId = (int)records[id].Integer("categoryId"),
                Level = (int)records[id].Integer("level"),
                FirstObjective = objectives.Count,
                ObjectiveCount = own.Length,
            });
            objectives.AddRange(own);
        }

        return new AchievementCatalog(achievements.ToArray(), objectives.ToArray(), Array.Empty<AchievementCategory>());
    }

    // One for each thing that meets it; one that asks for nothing the tables name keeps its text alone.
    private static AchievementObjective[] ObjectivesOf(UnityFields record, IReadOnlySet<int> held, Dictionary<int, int> questOfObjective)
    {
        var id = (int)record.Integer("id");
        var nameId = held.Contains((int)record.Integer("nameId")) ? (int)record.Integer("nameId") : 0;
        var met = new List<AchievementObjective>();

        foreach (Match condition in Conditions().Matches(record.String("criterion")))
        {
            var value = int.Parse(condition.Groups[2].Value, CultureInfo.InvariantCulture);

            if (condition.Groups[1].Value is "Qf=")
                met.Add(new AchievementObjective { Id = id, NameId = nameId, QuestId = value });
            else if (condition.Groups[1].Value is "Qo>" && questOfObjective.TryGetValue(value, out var quest))
                met.Add(new AchievementObjective { Id = id, NameId = nameId, QuestId = quest });
            else if (condition.Groups[1].Value is "OA=")
                met.Add(new AchievementObjective { Id = id, NameId = nameId, AchievementId = value });
            else if (condition.Groups[1].Value is "PO=")
                met.Add(new AchievementObjective { Id = id, NameId = nameId, ItemId = value });
        }

        return met.Count > 0 ? [.. met] : [new AchievementObjective { Id = id, NameId = nameId }];
    }

    [GeneratedRegex(@"(Qf=|Qo>|OA=|PO=)(\d+)")]
    private static partial Regex Conditions();
}
