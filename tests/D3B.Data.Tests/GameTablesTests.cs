using D3B.Data.Achievements;
using D3B.Data.Banks;
using D3B.Data.Breeds;
using D3B.Data.Challenges;
using D3B.Data.Characteristics;
using D3B.Data.Dungeons;
using D3B.Data.Effects;
using D3B.Data.Hints;
using D3B.Data.Icons;
using D3B.Data.Interactives;
using D3B.Data.Items;
using D3B.Data.Jobs;
using D3B.Data.Monsters;
using D3B.Data.Mounts;
using D3B.Data.Npcs;
using D3B.Data.Quests;
using D3B.Data.Spells;
using D3B.Data.Tests.Packs;
using D3B.Data.TreasureHunts;

namespace D3B.Data.Tests;

public sealed class GameTablesTests : IDisposable
{
    private static readonly int[] _drawnEnds = [2];
    private static readonly int[] _drawnGraphics = [3, 4];

    private readonly TemporaryDirectory _directory = new();

    public void Dispose()
    {
        _directory.Dispose();
    }

    [Fact]
    public void EachTableReadsBackFromAPackOnce()
    {
        using var pack = TestPacks.Open(_directory, TestPacks.Write(writer =>
        {
            writer.Add(ItemCatalog.EntryName, TestTables.Items());
            writer.Add(WeaponCatalog.EntryName, TestTables.Weapons());
            writer.Add(JobCatalog.EntryName, TestTables.Jobs());
            writer.Add(InteractiveCatalog.EntryName, TestTables.Interactives());
            writer.Add(BankCatalog.EntryName, TestTables.Banks());
            writer.Add(NpcCatalog.EntryName, TestTables.Npcs());
            writer.Add(IconCatalog.EntryName, TestTables.Icons());
            writer.Add(HintCatalog.EntryName, TestTables.Hints());
            writer.Add(ChallengeCatalog.EntryName, TestTables.Challenges());
            writer.Add(DungeonCatalog.EntryName, TestTables.Dungeons());
            writer.Add(QuestCatalog.EntryName, TestTables.Quests());
            writer.Add(AchievementCatalog.EntryName, TestTables.Achievements());
            writer.Add(AchievementCatalog.QuestsEntryName, TestTables.QuestAchievements());
            writer.Add(DofusCatalog.EntryName, TestTables.Dofus());
            writer.Add(MountCatalog.EntryName, TestTables.Mounts());
            writer.Add(ClueCatalog.EntryName, new ClueCatalog(new Clue[] { new(868, 9) }));
            writer.Add(ItemLineCatalog.EntryName, new ItemLineCatalog(new ItemLine[] { new(1, 118, 1, 1), new(2_411, 118, 16, 20), new(2_411, 126, 16, 20) }));
            writer.Add(RecipeCatalog.EntryName, new RecipeCatalog(new RecipeLine[] { new(2_411, 27, 303, 3, 63), new(2_411, 27, 304, 5, 63) }));
            writer.Add(MapDrawings.EntryName, new MapDrawings(new long[] { 5 }, _drawnEnds, _drawnGraphics));
            writer.Add(SpellCatalog.EntryName, TestTables.Spells());
            writer.Add(SpellStateCatalog.EntryName, TestTables.States());
            writer.Add(EffectCatalog.EntryName, TestTables.Effects());
            writer.Add(MonsterCatalog.EntryName, TestTables.Monsters());
            writer.Add(DropCatalog.EntryName, TestTables.Drops());
            writer.Add(BreedCatalog.EntryName, TestTables.Breeds());
            writer.Add(CharacteristicCatalog.EntryName, TestTables.Characteristics());
        }));

        var tables = new GameTables(pack);

        Assert.Same(tables.Items, tables.Items);
        Assert.Same(tables.Weapons, tables.Weapons);
        Assert.Same(tables.Jobs, tables.Jobs);
        Assert.Same(tables.Interactives, tables.Interactives);
        Assert.Same(tables.Banks, tables.Banks);
        Assert.Same(tables.Npcs, tables.Npcs);
        Assert.Equal(TestTables.Npcs().Npcs.ToArray(), tables.Npcs.Npcs.ToArray());
        Assert.Equal(TestTables.Npcs().Replies.ToArray(), tables.Npcs.Replies.ToArray());
        Assert.Equal(TestTables.Npcs().Questions.ToArray(), tables.Npcs.Questions.ToArray());
        Assert.Same(tables.Icons, tables.Icons);
        Assert.Same(tables.Hints, tables.Hints);
        Assert.Equal(TestTables.Hints().Hints.ToArray(), tables.Hints.Hints.ToArray());
        Assert.Equal(TestTables.Hints().Categories.ToArray(), tables.Hints.Categories.ToArray());
        Assert.Equal(TestTables.Hints().Icons.Ids.ToArray(), tables.Hints.Icons.Ids.ToArray());
        Assert.Same(tables.Challenges, tables.Challenges);
        Assert.Equal(TestTables.Challenges().Challenges.ToArray(), tables.Challenges.Challenges.ToArray());
        Assert.Equal(TestTables.Challenges().Completions.ToArray(), tables.Challenges.Completions.ToArray());
        Assert.Same(tables.Dungeons, tables.Dungeons);
        Assert.Equal(TestTables.Achievements().Achievements.ToArray(), tables.Achievements.Achievements.ToArray());
        Assert.Equal(TestTables.QuestAchievements().Objectives.ToArray(), tables.QuestAchievements.Objectives.ToArray());
        Assert.Equal(TestTables.QuestAchievements().Categories.ToArray(), tables.QuestAchievements.Categories.ToArray());
        Assert.Equal(TestTables.Dungeons().Dungeons.ToArray(), tables.Dungeons.Dungeons.ToArray());
        Assert.Equal(TestTables.Dungeons().Rooms.ToArray(), tables.Dungeons.Rooms.ToArray());
        Assert.Equal(TestTables.Dungeons().Confirmations.ToArray(), tables.Dungeons.Confirmations.ToArray());
        Assert.Same(tables.Quests, tables.Quests);
        Assert.Equal(TestTables.Quests().Quests.ToArray(), tables.Quests.Quests.ToArray());
        Assert.Equal(TestTables.Quests().Objectives.ToArray(), tables.Quests.Objectives.ToArray());
        Assert.Equal(TestTables.Quests().Starts.ToArray(), tables.Quests.Starts.ToArray());
        Assert.Equal(TestTables.Quests().Criteria.ToArray(), tables.Quests.Criteria.ToArray());
        Assert.Same(tables.Dofus, tables.Dofus);
        Assert.Equal(TestTables.Dofus().Sources.ToArray(), tables.Dofus.Sources.ToArray());
        Assert.Equal(TestTables.Dofus().Achievements.Objectives.ToArray(), tables.Dofus.Achievements.Objectives.ToArray());
        Assert.Same(tables.Mounts, tables.Mounts);
        Assert.True(tables.Mounts.TryGetMount(33_003, out var bred) && !bred.IsWild);
        Assert.Equal([new MountPair(33_001, 33_002)], tables.Mounts.PairsOf(bred).ToArray());
        Assert.Equal(TestTables.Mounts().Fuels.ToArray(), tables.Mounts.Fuels.ToArray());
        Assert.Equal(TestTables.Mounts().Tiers.ToArray(), tables.Mounts.Tiers.ToArray());
        Assert.Same(tables.Clues, tables.Clues);
        Assert.Equal([118, 126], tables.ItemLines.LinesOf(2_411).ToArray().Select(line => line.EffectId));
        Assert.Equal(1, tables.ItemLines.LinesOf(1).Length);
        Assert.True(tables.ItemLines.LinesOf(2).IsEmpty);
        Assert.Equal([(303, 3), (304, 5)], tables.Recipes.LinesOf(2_411).ToArray().Select(line => (line.IngredientId, line.Quantity)));
        Assert.True(tables.Clues.TryGetClue(868, out var clue));
        Assert.Equal(9, clue.NameId);
        Assert.Same(tables.Drawings, tables.Drawings);
        Assert.Equal(_drawnGraphics, tables.Drawings.OfMap(5).ToArray());
        Assert.Same(tables.Achievements, tables.Achievements);
        Assert.Equal(TestTables.Achievements().Objectives.ToArray(), tables.Achievements.Objectives.ToArray());
        Assert.Same(tables.Spells, tables.Spells);
        Assert.Same(tables.States, tables.States);
        Assert.Same(tables.Effects, tables.Effects);
        Assert.Same(tables.Monsters, tables.Monsters);
        Assert.Same(tables.Drops, tables.Drops);
        Assert.Equal(TestTables.Drops().Drops.ToArray(), tables.Drops.Drops.ToArray());
        Assert.Equal(TestTables.Drops().Criteria.ToArray(), tables.Drops.Criteria.ToArray());
        Assert.Same(tables.Breeds, tables.Breeds);
        Assert.Same(tables.Characteristics, tables.Characteristics);
        Assert.Equal(TestTables.Items().Items.ToArray(), tables.Items.Items.ToArray());
        Assert.Equal(TestTables.Items().Types.ToArray(), tables.Items.Types.ToArray());
        Assert.Equal(TestTables.Weapons().Weapons.ToArray(), tables.Weapons.Weapons.ToArray());
        Assert.Equal(TestTables.Weapons().Effects.ToArray(), tables.Weapons.Effects.ToArray());
        Assert.Equal(TestTables.Weapons().Types.ToArray(), tables.Weapons.Types.ToArray());
        Assert.Equal(TestTables.Weapons().Zones.ToArray(), tables.Weapons.Zones.ToArray());
        Assert.Equal(TestTables.Jobs().Jobs.ToArray(), tables.Jobs.Jobs.ToArray());
        Assert.Equal(TestTables.Jobs().Skills.ToArray(), tables.Jobs.Skills.ToArray());
        Assert.Equal(TestTables.Interactives().Interactives.ToArray(), tables.Interactives.Interactives.ToArray());
        Assert.Equal(TestTables.Banks().Banks.ToArray(), tables.Banks.Banks.ToArray());
        Assert.Equal(TestTables.Banks().Bankers.ToArray(), tables.Banks.Bankers.ToArray());
        Assert.Equal(TestTables.Banks().Replies.ToArray(), tables.Banks.Replies.ToArray());
        Assert.Equal(TestTables.Icons().Items.Ids.ToArray(), tables.Icons.Items.Ids.ToArray());
        Assert.Equal(TestTables.Icons().Items.Pixels.ToArray(), tables.Icons.Items.Pixels.ToArray());
        Assert.Equal(TestTables.Icons().Jobs.Ids.ToArray(), tables.Icons.Jobs.Ids.ToArray());
        Assert.Equal(TestTables.Icons().Jobs.Pixels.ToArray(), tables.Icons.Jobs.Pixels.ToArray());
        Assert.Equal(48, tables.Icons.Spells.Size);
        Assert.Equal(TestTables.Icons().Spells.Ids.ToArray(), tables.Icons.Spells.Ids.ToArray());
        Assert.Equal(TestTables.Icons().Spells.Pixels.ToArray(), tables.Icons.Spells.Pixels.ToArray());
        Assert.Equal(64, tables.Icons.Monsters.Size);
        Assert.Equal(TestTables.Icons().Monsters.Ids.ToArray(), tables.Icons.Monsters.Ids.ToArray());
        Assert.Equal(TestTables.Icons().Monsters.Pixels.ToArray(), tables.Icons.Monsters.Pixels.ToArray());
        Assert.Equal(TestTables.Spells().Spells.ToArray(), tables.Spells.Spells.ToArray());
        Assert.Equal(TestTables.Spells().Levels.ToArray(), tables.Spells.Levels.ToArray());
        Assert.Equal(TestTables.Spells().Effects.ToArray(), tables.Spells.Effects.ToArray());
        Assert.Equal(TestTables.Spells().PreviewZones.ToArray(), tables.Spells.PreviewZones.ToArray());
        Assert.Equal(TestTables.Spells().Strings.ToArray(), tables.Spells.Strings.ToArray());
        Assert.Equal(TestTables.Spells().Variants.ToArray(), tables.Spells.Variants.ToArray());
        Assert.Equal(TestTables.Spells().Bombs.ToArray(), tables.Spells.Bombs.ToArray());
        Assert.Equal(TestTables.States().States.ToArray(), tables.States.States.ToArray());
        Assert.Equal(TestTables.Effects().Effects.ToArray(), tables.Effects.Effects.ToArray());
        Assert.Equal(TestTables.Monsters().Monsters.ToArray(), tables.Monsters.Monsters.ToArray());
        Assert.Equal(TestTables.Monsters().Grades.ToArray(), tables.Monsters.Grades.ToArray());
        Assert.Equal(TestTables.Monsters().SpellGrades.ToArray(), tables.Monsters.SpellGrades.ToArray());
        Assert.Equal(TestTables.Breeds().StatCosts.ToArray(), tables.Breeds.StatCosts.ToArray());
        Assert.Equal(TestTables.Characteristics().Formulas.ToArray(), tables.Characteristics.Formulas.ToArray());
    }

    [Fact]
    public void AMissingTableIsReportedEachTimeItIsAskedFor()
    {
        using var pack = TestPacks.Open(_directory, TestPacks.Write(writer => writer.Add("records/1", TestPacks.Record(1))));

        var tables = new GameTables(pack);

        Assert.Throws<KeyNotFoundException>(() => tables.Items);
        Assert.Throws<KeyNotFoundException>(() => tables.Items);
        Assert.Throws<KeyNotFoundException>(() => tables.Weapons);
        Assert.Throws<KeyNotFoundException>(() => tables.Jobs);
        Assert.Throws<KeyNotFoundException>(() => tables.Interactives);
        Assert.Throws<KeyNotFoundException>(() => tables.Banks);
        Assert.Throws<KeyNotFoundException>(() => tables.Icons);
        Assert.Throws<KeyNotFoundException>(() => tables.Spells);
        Assert.Throws<KeyNotFoundException>(() => tables.States);
        Assert.Throws<KeyNotFoundException>(() => tables.Effects);
        Assert.Throws<KeyNotFoundException>(() => tables.Monsters);
        Assert.Throws<KeyNotFoundException>(() => tables.Breeds);
        Assert.Throws<KeyNotFoundException>(() => tables.Characteristics);
    }
}
