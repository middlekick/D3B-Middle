using System.Globalization;
using System.Text.RegularExpressions;
using D3B.Data.Achievements;
using D3B.Data.Monsters;
using D3B.Data.Quests;
using D3B.Data.Texts;
using D3B.Scripts.Unity;

namespace D3B.Scripts.Extract;

/// <summary>Reads the client's quests, and its achievements that ask for monsters beaten with a challenge won or for quests finished.</summary>
/// <remarks>
/// <para>
/// A wanted notice does not say its monster: it is found by its French name, the notice's being "On recherche" then the
/// bounty's (D643). The achievements' monsters are in their criteria, <c>(Ef>monster,0)</c>; those asking for a kind of server
/// besides are another server's and are left out. The quests' name theirs, <c>(Qf=quest)</c>, or several any of which
/// does, <c>(Qf=quest|Qf=other)</c> (D647).
/// </para>
/// <para>The extraction fails when a table is empty, a quest names a text a language lacks, or fewer than half of the notices find their monster.</para>
/// </remarks>
internal static partial class QuestsExtractor
{
    // The achievements of the monsters: the category the client files their regions under.
    private const int MonsterAchievements = 25;

    // The achievements of the quests, likewise by zone.
    private const int QuestAchievements = 8;

    private const string WantedBeginning = "On recherche ";

    private static readonly string[] _tables = ["quests", "queststeps", "questobjectives", "questcategories", "achievements", "achievementobjectives", "achievementcategories"];
    private static readonly string[] _articles = ["le ", "la ", "les ", "l'"];

    public static IReadOnlyList<string> Inputs(ClientInstall client)
    {
        return [.. _tables.Select(table => UnityDataTable.PathOf(client, table))];
    }

    public static AchievementCatalog ReadMonsterAchievements(ClientInstall client, IReadOnlySet<int> held)
    {
        var achievements = ReadAchievements(client, held, MonsterAchievements, static (id, criterion) =>
            [new AchievementObjective { Id = id, MonsterId = BeatenWithAChallenge().Match(criterion) is { Success: true } match ? int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture) : 0 }]);

        Console.WriteLine($"Achievements: {achievements.Achievements.Length:N0} asking for {achievements.Objectives.ToArray().Where(objective => objective.MonsterId > 0).Select(objective => objective.MonsterId).Distinct().Count():N0} monsters beaten with a challenge won");

        return achievements;
    }

    public static AchievementCatalog ReadQuestAchievements(ClientInstall client, IReadOnlySet<int> held)
    {
        var achievements = ReadAchievements(client, held, QuestAchievements, static (id, criterion) => QuestsFinished().IsMatch(criterion)
            ? [.. QuestFinished().Matches(criterion).Select(match => new AchievementObjective { Id = id, QuestId = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture) })]
            : [new AchievementObjective { Id = id }]);

        Console.WriteLine($"Achievements: {achievements.Achievements.Length:N0} asking for {achievements.Objectives.ToArray().Where(objective => objective.QuestId > 0).Select(objective => objective.QuestId).Distinct().Count():N0} quests finished");

        return achievements;
    }

    private static AchievementCatalog ReadAchievements(ClientInstall client, IReadOnlySet<int> held, int parent, Func<int, string, AchievementObjective[]> read)
    {
        var categories = UnityDataTable.ReadById(client, "achievementcategories")
            .Where(record => record.Integer("parentId") == parent || record.Integer("id") == parent)
            .ToDictionary(record => record.Integer("id"), record => (int)record.Integer("nameId"));
        var criteria = UnityDataTable.ReadById(client, "achievementobjectives").ToDictionary(record => record.Integer("id"), record => record.String("criterion"));
        var achievements = new List<Achievement>();
        var objectives = new List<AchievementObjective>();

        foreach (var record in UnityDataTable.ReadById(client, "achievements").OrderBy(record => record.Integer("id")))
        {
            if (!categories.ContainsKey(record.Integer("categoryId")))
                continue;

            var own = record.Int32Array("objectiveIds")
                .Where(id => criteria.ContainsKey(id))
                .SelectMany(id => read(id, criteria[id]))
                .ToArray();

            if (own.All(objective => objective is { MonsterId: 0, QuestId: 0 }))
                continue;

            var nameId = (int)record.Integer("nameId");

            achievements.Add(new Achievement
            {
                Id = (int)record.Integer("id"),
                NameId = held.Contains(nameId) ? nameId : throw new InvalidDataException($"Achievement {record.Integer("id")} names text {nameId}, which a language lacks."),
                CategoryId = (int)record.Integer("categoryId"),
                Level = (int)record.Integer("level"),
                FirstObjective = objectives.Count,
                ObjectiveCount = own.Length,
            });
            objectives.AddRange(own);
        }

        if (achievements.Count is 0)
            throw new InvalidDataException($"No achievement of the client under category {parent} is of the kind the extractor measured.");

        var named = achievements.Select(achievement => achievement.CategoryId)
            .Distinct()
            .Order()
            .Select(id => new AchievementCategory(id, held.Contains(categories[id]) ? categories[id] : throw new InvalidDataException($"The achievements' category {id} names text {categories[id]}, which a language lacks.")));

        return new AchievementCatalog(achievements.ToArray(), objectives.ToArray(), named.ToArray());
    }

    public static QuestCatalog Read(ClientInstall client, IReadOnlySet<int> held, MonsterCatalog monsters)
    {
        var french = TextsExtractor.Open(client, TextLanguages.French);
        var texts = french.Texts.ToDictionary(text => text.Id, text => text.Offset);
        var steps = UnityDataTable.ReadById(client, "queststeps").ToDictionary(record => record.Integer("id"), record => record.Int32Array("objectiveIds"));
        var asked = UnityDataTable.ReadById(client, "questobjectives").ToDictionary(record => record.Integer("id"));
        var bounties = monsters.Monsters.ToArray()
            .Where(monster => monster.IsBounty && texts.ContainsKey(monster.NameId))
            .Select(monster => (Name: Bare(french.TextAt(texts[monster.NameId])), monster.Id))
            .ToArray();
        var quests = new List<Quest>();
        var objectives = new List<QuestObjective>();
        var starts = new List<QuestStart>();
        var criteria = new List<string>();
        int notices = 0, found = 0;

        foreach (var record in UnityDataTable.ReadById(client, "quests").OrderBy(record => record.Integer("id")))
        {
            var id = (int)record.Integer("id");
            var categoryId = (int)record.Integer("categoryId");
            var nameId = (int)record.Integer("nameId");

            if (record.Integer("isEvent") is not 0 && categoryId is not QuestCategory.Almanax)
                continue;

            if (!held.Contains(nameId))
                throw new InvalidDataException($"Quest {id} names text {nameId}, which a language lacks.");

            var own = record.Int32Array("stepIds")
                .Where(step => steps.ContainsKey(step))
                .SelectMany(step => steps[step].Where(objective => asked.ContainsKey(objective)).Select(objective => ObjectiveOf(asked[objective], step, held)))
                .ToArray();
            var places = record.Items("startPosition").Select(start => new QuestStart(start.Integer("mapId"), (int)start.Integer("npcId"))).ToArray();
            var wanted = 0;

            if (categoryId is QuestCategory.Wanted && french.TextAt(texts[nameId]) is var title && title.StartsWith(WantedBeginning, StringComparison.Ordinal))
            {
                var name = Bare(title[WantedBeginning.Length..]);

                wanted = bounties.FirstOrDefault(bounty => bounty.Name == name) is { Id: > 0 } exact
                    ? exact.Id
                    : bounties.FirstOrDefault(bounty => bounty.Name.Length > 4 && (bounty.Name.Contains(name, StringComparison.Ordinal) || name.Contains(bounty.Name, StringComparison.Ordinal))).Id;
                notices++;
                found += wanted > 0 ? 1 : 0;
            }

            quests.Add(new Quest
            {
                Id = id,
                NameId = nameId,
                CategoryId = categoryId,
                Level = (int)record.Integer("levelMin"),
                WantedMonsterId = wanted,
                IsDungeon = record.Integer("isDungeonQuest") is not 0,
                Repeats = record.Integer("repeatType") is not 0,
                FirstObjective = objectives.Count,
                ObjectiveCount = own.Length,
                FirstStart = starts.Count,
                StartCount = places.Length,
            });
            objectives.AddRange(own);
            starts.AddRange(places);
            criteria.Add(record.String("startCriterion"));
        }

        if (quests.Count is 0 || found * 2 < notices)
            throw new InvalidDataException($"The client's quests are not what the extractor measured: {quests.Count:N0} quests, {found:N0} monsters of {notices:N0} notices.");

        var named = quests.Select(quest => quest.CategoryId).ToHashSet();
        var categories = UnityDataTable.ReadById(client, "questcategories")
            .Select(record => new QuestCategory((int)record.Integer("id"), (int)record.Integer("nameId")))
            .Where(category => named.Contains(category.Id) && held.Contains(category.NameId))
            .OrderBy(category => category.Id)
            .ToArray();

        Console.WriteLine($"Quests: {quests.Count:N0} in {categories.Length:N0} categories, {objectives.Count:N0} objectives; {found:N0} of {notices:N0} notices name a bounty");

        return new QuestCatalog(quests.ToArray(), objectives.ToArray(), starts.ToArray(), criteria.ToArray(), categories);
    }

    private static QuestObjective ObjectiveOf(UnityFields record, int stepId, IReadOnlySet<int> held)
    {
        var parameters = record.Nested("parameters");
        var at = record.Nested("coords");
        var kind = (QuestObjectiveKind)record.Integer("typeId");
        var target = (int)parameters.Integer("parameter0");

        return new QuestObjective
        {
            Id = (int)record.Integer("id"),
            StepId = stepId,
            Kind = kind,
            Target = IsText(kind) && !held.Contains(target) ? 0 : target,
            Detail = (int)parameters.Integer("parameter1"),
            Count = (int)parameters.Integer("parameter2"),
            MapId = Math.Max(0, record.Integer("mapId")),
            X = (int)at.Integer("x"),
            Y = (int)at.Integer("y"),
        };
    }

    /// <summary>Tells whether an objective's target is a text.</summary>
    public static bool IsText(QuestObjectiveKind kind)
    {
        return kind is QuestObjectiveKind.Free or QuestObjectiveKind.DiscoverMap;
    }

    // A name as notices and bounties both give it: without its article nor its capitals.
    private static string Bare(string name)
    {
        var lower = name.Trim().Replace('’', '\'').ToLowerInvariant();

        return _articles.FirstOrDefault(article => lower.StartsWith(article, StringComparison.Ordinal)) is { } found ? lower[found.Length..] : lower;
    }

    [GeneratedRegex(@"^\(?Ef>(\d+),0\)?$")]
    private static partial Regex BeatenWithAChallenge();

    [GeneratedRegex(@"^\(?Qf=\d+(\|Qf=\d+)*\)?$")]
    private static partial Regex QuestsFinished();

    [GeneratedRegex(@"Qf=(\d+)")]
    private static partial Regex QuestFinished();
}
