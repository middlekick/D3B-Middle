using D3B.Bot.Stocks;
using D3B.Storage.Accounts;
using D3B.Storage.Archmonsters;
using D3B.Storage.Banks;
using D3B.Storage.Breeding;
using D3B.Storage.Crafts;
using D3B.Storage.Dungeons;
using D3B.Storage.Events;
using D3B.Storage.Fights;
using D3B.Storage.Graphics;
using D3B.Storage.Harvests;
using D3B.Storage.Ledgers;
using D3B.Storage.Npcs;
using D3B.Storage.Prices;
using D3B.Storage.Quests;
using D3B.Storage.Runs;
using D3B.Storage.Smithmagic;
using D3B.Storage.Stocks;
using D3B.Storage.TreasureHunts;
using D3B.Storage.Variables;
using Microsoft.EntityFrameworkCore;

namespace D3B.Storage;

/// <summary>D3B's database: the accounts and characters it saw, what the bots learned of the maps' graphics and resources, the NPCs and the fights' placement cells, the runs, and the variables the characters keep (D100, D138, D275, D298).</summary>
/// <remarks>The profiles left it for the project's files at session 7b (D296, D304).</remarks>
public sealed class StorageContext : DbContext
{
    /// <summary>Gets the accounts.</summary>
    public DbSet<KnownAccount> Accounts => Set<KnownAccount>();

    /// <summary>Gets the characters.</summary>
    public DbSet<KnownCharacter> Characters => Set<KnownCharacter>();

    /// <summary>Gets the graphics the bots learned.</summary>
    public DbSet<LearnedGraphic> Graphics => Set<LearnedGraphic>();

    /// <summary>Gets how long the resources take to grow back, by the skill that gathers each (D145).</summary>
    public DbSet<LearnedRegrowth> Regrowths => Set<LearnedRegrowth>();

    /// <summary>Gets what each map holds, its elements that gather a resource, as the bots saw it (D584).</summary>
    public DbSet<LearnedSighting> Sightings => Set<LearnedSighting>();

    /// <summary>Gets the fights' placement cells, the map fought on and the one left, as the bots saw fights begin (D275).</summary>
    public DbSet<LearnedPlacement> Placements => Set<LearnedPlacement>();

    /// <summary>Gets the NPCs the bots saw on the maps (D383).</summary>
    public DbSet<LearnedMapNpc> MapNpcs => Set<LearnedMapNpc>();

    /// <summary>Gets the questions the NPCs asked, with the replies they offered (D383).</summary>
    public DbSet<LearnedNpcQuestion> NpcQuestions => Set<LearnedNpcQuestion>();

    /// <summary>Gets what followed the replies given to the NPCs (D383).</summary>
    public DbSet<LearnedNpcOutcome> NpcOutcomes => Set<LearnedNpcOutcome>();

    /// <summary>Gets the runs of the activities, for the statistics (D146).</summary>
    public DbSet<RunRecord> Runs => Set<RunRecord>();

    /// <summary>Gets the operations of the characters' kamas (D741).</summary>
    public DbSet<KeptOperation> Operations => Set<KeptOperation>();

    /// <summary>Gets what the characters' purses held last (D741).</summary>
    public DbSet<KeptPurse> Purses => Set<KeptPurse>();

    /// <summary>Gets what each place of the characters' held (D747).</summary>
    public DbSet<KeptStock> Stocks => Set<KeptStock>();

    /// <summary>Gets the lots they have on sale (D746).</summary>
    public DbSet<KnownLot> Lots => Set<KnownLot>();

    /// <summary>Gets what they owned at the end of each day, by server (D748).</summary>
    public DbSet<KeptWealth> Wealth => Set<KeptWealth>();

    /// <summary>Gets the owner's rules on what may leave (D750).</summary>
    public DbSet<StockRule> StockRules => Set<StockRule>();

    /// <summary>Gets what happened while D3B ran (D759).</summary>
    public DbSet<KeptEvent> Events => Set<KeptEvent>();

    /// <summary>Gets the variables the characters keep (D298).</summary>
    public DbSet<KeptVariable> Variables => Set<KeptVariable>();

    /// <summary>Gets what each account's bank held when a bot last read it (D623).</summary>
    public DbSet<KeptBank> Banks => Set<KeptBank>();

    /// <summary>Gets the items' average prices, a day's list each (D654).</summary>
    public DbSet<KeptPrices> Prices => Set<KeptPrices>();

    /// <summary>Gets what each item was last read at in the auction house (D694).</summary>
    public DbSet<KeptMarketPrice> Market => Set<KeptMarketPrice>();

    /// <summary>Gets what the items were read at in the auction house, hour by hour (D755).</summary>
    public DbSet<KeptMarketReading> MarketReadings => Set<KeptMarketReading>();

    /// <summary>Gets each account's mounts (D723).</summary>
    public DbSet<KeptStable> Stables => Set<KeptStable>();

    /// <summary>Gets every item crushed (D718).</summary>
    public DbSet<KeptCrush> Crushes => Set<KeptCrush>();

    /// <summary>Gets every craft (D786).</summary>
    public DbSet<KeptCraft> Crafts => Set<KeptCraft>();

    /// <summary>Gets the runes put on items (D815).</summary>
    public DbSet<KeptRune> Runes => Set<KeptRune>();

    /// <summary>Gets where each archmonster was last seen (D710).</summary>
    public DbSet<KeptArchmonster> Archmonsters => Set<KeptArchmonster>();

    /// <summary>Gets the tries at the dungeons (D774).</summary>
    public DbSet<KeptDungeonPass> DungeonPasses => Set<KeptDungeonPass>();

    /// <summary>Gets the fights told in detail (D803).</summary>
    public DbSet<KeptFight> Fights => Set<KeptFight>();

    /// <summary>Gets the maps the treasure hunts' clues were found on (D660).</summary>
    public DbSet<KeptClue> Clues => Set<KeptClue>();

    /// <summary>Gets how the quests' objectives were met (D664).</summary>
    public DbSet<KeptLesson> Lessons => Set<KeptLesson>();

    /// <summary>Gets where the wanted notices learned hang (D665).</summary>
    public DbSet<KeptNotice> Notices => Set<KeptNotice>();

    /// <summary>Gets the quests' steps left to the player (D811).</summary>
    public DbSet<KeptHand> QuestHands => Set<KeptHand>();

    /// <summary>Gets how long the quests' steps took (D812).</summary>
    public DbSet<KeptQuestTime> QuestTimes => Set<KeptQuestTime>();

    /// <summary>Initializes a new instance of the <see cref="StorageContext"/> class.</summary>
    /// <param name="options">The context's options: SQLite, on the database's file.</param>
    public StorageContext(DbContextOptions<StorageContext> options)
        : base(options)
    {
    }

    /// <inheritdoc/>
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.Entity<KnownAccount>(account =>
        {
            account.ToTable("Accounts");
            account.HasKey(known => known.Id);
            account.Property(known => known.Id).ValueGeneratedNever();
        });

        modelBuilder.Entity<LearnedGraphic>(graphic =>
        {
            graphic.ToTable("Graphics");
            graphic.HasKey(learned => learned.GfxId);
            graphic.Property(learned => learned.GfxId).ValueGeneratedNever();
        });

        modelBuilder.Entity<LearnedRegrowth>(regrowth =>
        {
            regrowth.ToTable("Regrowths");
            regrowth.HasKey(learned => learned.SkillId);
            regrowth.Property(learned => learned.SkillId).ValueGeneratedNever();
        });

        modelBuilder.Entity<LearnedSighting>(sighting =>
        {
            sighting.ToTable("Sightings");
            sighting.HasKey(learned => learned.MapId);
            sighting.Property(learned => learned.MapId).ValueGeneratedNever();
            sighting.Property(learned => learned.Elements).HasConversion(elements => SightingJson.Write(elements), json => SightingJson.Read(json), SightingJson.ElementsComparer);
        });

        modelBuilder.Entity<LearnedPlacement>(placement =>
        {
            placement.ToTable("Placements");
            placement.HasKey(learned => new { learned.FromMapId, learned.MapId, learned.RedCells, learned.BlueCells });
        });

        modelBuilder.Entity<LearnedMapNpc>(npc =>
        {
            npc.ToTable("MapNpcs");
            npc.HasKey(learned => new { learned.MapId, learned.NpcId });
        });

        modelBuilder.Entity<LearnedNpcQuestion>(question =>
        {
            question.ToTable("NpcQuestions");
            question.HasKey(learned => new { learned.MapId, learned.NpcId, learned.MessageId, learned.Replies });
        });

        modelBuilder.Entity<LearnedNpcOutcome>(outcome =>
        {
            outcome.ToTable("NpcOutcomes");
            outcome.HasKey(learned => new { learned.MapId, learned.NpcId, learned.MessageId, learned.ReplyId, learned.Kind, learned.Target });
        });

        modelBuilder.Entity<RunRecord>(run =>
        {
            run.ToTable("Runs");
            run.HasKey(record => record.Id);
            run.Property(record => record.Items).HasConversion(items => RunJson.Write(items), json => RunJson.ReadItems(json), RunJson.ItemsComparer);
            run.Property(record => record.Jobs).HasConversion(jobs => RunJson.Write(jobs), json => RunJson.ReadJobs(json), RunJson.JobsComparer);
            run.Property(record => record.Reasons).HasConversion(reasons => RunJson.Write(reasons), json => RunJson.ReadReasons(json), RunJson.ReasonsComparer).HasDefaultValueSql("'[]'");
            run.Property(record => record.Marks).HasConversion(marks => RunJson.Write(marks), json => RunJson.ReadMarks(json), RunJson.MarksComparer).HasDefaultValueSql("'[]'");
            run.Property(record => record.Prices).HasConversion(prices => RunJson.Write(prices), json => RunJson.ReadItems(json), RunJson.ItemsComparer);
            run.Property(record => record.Times).HasConversion(times => RunJson.Write(times), json => RunJson.ReadItems(json), RunJson.ItemsComparer).HasDefaultValueSql("'{}'");
        });

        modelBuilder.Entity<KeptOperation>(operation =>
        {
            operation.ToTable("Operations");
            operation.HasKey(kept => kept.Id);
            operation.HasIndex(kept => kept.Key).IsUnique();
            operation.Ignore(kept => kept.Character);
        });

        modelBuilder.Entity<KeptPurse>(purse =>
        {
            purse.ToTable("Purses");
            purse.HasKey(kept => new { kept.AccountId, kept.CharacterId });
        });

        modelBuilder.Entity<KeptStock>(stock =>
        {
            stock.ToTable("Stocks");
            stock.HasKey(kept => new { kept.Place, kept.AccountId, kept.ServerId, kept.CharacterId });
        });

        modelBuilder.Entity<KnownLot>(lot =>
        {
            lot.ToTable("Lots");
            lot.HasKey(kept => new { kept.AccountId, kept.Uid });
            lot.Ignore(kept => kept.PutAt);
        });

        modelBuilder.Entity<KeptWealth>(wealth =>
        {
            wealth.ToTable("Wealth");
            wealth.HasKey(kept => new { kept.Day, kept.ServerId });
        });

        modelBuilder.Entity<StockRule>(rule =>
        {
            rule.ToTable("StockRules");
            rule.Property(kept => kept.Id).ValueGeneratedNever();
        });

        modelBuilder.Entity<KeptEvent>(happened =>
        {
            happened.ToTable("Events");
            happened.Property(kept => kept.Id).ValueGeneratedNever();
            happened.Property(kept => kept.Doing).HasConversion(doing => RunJson.Write(doing), json => RunJson.ReadReason(json));
            happened.Property(kept => kept.Reason).HasConversion(reason => RunJson.Write(reason), json => RunJson.ReadReason(json));
        });

        modelBuilder.Entity<KeptFight>(fight =>
        {
            fight.ToTable("Fights");
            fight.Property(kept => kept.Id).ValueGeneratedNever();
        });

        modelBuilder.Entity<KeptDungeonPass>(pass =>
        {
            pass.ToTable("DungeonPasses");
            pass.Property(kept => kept.Id).ValueGeneratedNever();
            pass.Property(kept => kept.Items).HasConversion(items => RunJson.Write(items), json => RunJson.ReadItems(json), RunJson.ItemsComparer);
            pass.Property(kept => kept.Spent).HasConversion(items => RunJson.Write(items), json => RunJson.ReadItems(json), RunJson.ItemsComparer);
            pass.Property(kept => kept.Souls).HasConversion(items => RunJson.Write(items), json => RunJson.ReadItems(json), RunJson.ItemsComparer);
            pass.Property(kept => kept.Reason).HasConversion(reason => RunJson.Write(reason), json => RunJson.ReadReason(json));
        });

        modelBuilder.Entity<KeptVariable>(variable =>
        {
            variable.ToTable("Variables");
            // No key to the characters: a rule may set one as its connection begins, before the relay's record of it is written.
            variable.HasKey(kept => new { kept.AccountId, kept.CharacterId, kept.Name });
        });

        modelBuilder.Entity<KeptBank>(bank =>
        {
            bank.ToTable("Banks");

            // No key to the accounts: forgetting one leaves its bank's counts, which a fight for items reads again if it is back.
            bank.HasKey(kept => new { kept.AccountId, kept.ServerId });
        });

        modelBuilder.Entity<KeptPrices>(prices =>
        {
            prices.ToTable("Prices");
            prices.HasKey(kept => new { kept.ServerId, kept.Day });
        });

        modelBuilder.Entity<KeptMarketPrice>(market =>
        {
            market.ToTable("Market");
            market.HasKey(kept => new { kept.ServerId, kept.ItemId });
        });

        modelBuilder.Entity<KeptMarketReading>(reading =>
        {
            reading.ToTable("MarketReadings");
            reading.HasKey(kept => new { kept.ServerId, kept.ItemId, kept.Day, kept.Hour });
            reading.HasIndex(kept => new { kept.ServerId, kept.Day, kept.Hour });
        });

        modelBuilder.Entity<KeptStable>(stable =>
        {
            stable.ToTable("Stables");
            stable.HasKey(kept => kept.AccountId);
            stable.Property(kept => kept.AccountId).ValueGeneratedNever();
        });

        modelBuilder.Entity<KeptCrush>(crush =>
        {
            crush.ToTable("Crushes");
            crush.HasKey(kept => kept.Id);
        });

        modelBuilder.Entity<KeptRune>(rune =>
        {
            rune.ToTable("Runes");
            rune.HasKey(kept => kept.Id);
        });

        modelBuilder.Entity<KeptCraft>(craft =>
        {
            craft.ToTable("Crafts");
            craft.HasKey(kept => kept.Id);
        });

        modelBuilder.Entity<KeptArchmonster>(archmonster =>
        {
            archmonster.ToTable("Archmonsters");
            archmonster.HasKey(kept => kept.MonsterId);
            archmonster.Property(kept => kept.MonsterId).ValueGeneratedNever();
        });

        modelBuilder.Entity<KeptClue>(clue =>
        {
            clue.ToTable("Clues");
            clue.HasKey(kept => new { kept.ClueId, kept.MapId });
        });

        modelBuilder.Entity<KeptLesson>(lesson =>
        {
            lesson.ToTable("QuestLessons");
            lesson.HasKey(kept => kept.ObjectiveId);
            lesson.Property(kept => kept.ObjectiveId).ValueGeneratedNever();
        });

        modelBuilder.Entity<KeptHand>(hand =>
        {
            hand.ToTable("QuestHands");
            hand.HasKey(kept => new { kept.AccountId, kept.CharacterId, kept.QuestId, kept.ObjectiveId });
            hand.Property(kept => kept.Reason).HasConversion(reason => RunJson.Write(reason), json => RunJson.ReadReason(json));
        });
        modelBuilder.Entity<KeptQuestTime>().ToTable("QuestTimes");
        modelBuilder.Entity<KeptNotice>(notice =>
        {
            notice.ToTable("WantedNotices");
            notice.HasKey(kept => kept.QuestId);
            notice.Property(kept => kept.QuestId).ValueGeneratedNever();
        });

        modelBuilder.Entity<KnownCharacter>(character =>
        {
            character.ToTable("Characters");
            character.HasKey(known => new { known.AccountId, known.Id });
            character.Ignore(known => known.Key);

            // Forgetting an account forgets its characters. A profile is a file of the project, which no key here reaches (D296).
            character.HasOne<KnownAccount>().WithMany().HasForeignKey(known => known.AccountId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}
