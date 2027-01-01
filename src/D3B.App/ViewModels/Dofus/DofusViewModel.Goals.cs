using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.Bot.Archmonsters;
using D3B.Bot.Breeding;
using D3B.Bot.Characters;
using D3B.Bot.Quests;
using D3B.Data.Achievements;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.App.ViewModels.Dofus;

/// <summary>The goals followed, how far the collections are, what the goals share, and the steps left to the player (D810 to D813).</summary>
internal sealed partial class DofusViewModel
{
    private const int MostNamed = 5;
    private const int MostDone = 30;

    private readonly List<string> _followed;
    private SoulHarvest? _harvest;
    private BreedingBook? _stables;
    private GameTextFormatter? _says;
    private object? _tabSaid;
    private object? _handsSaid;

    /// <summary>Gets how far each collection is.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<CollectionViewModel> Collections { get; private set; } = [];

    /// <summary>Gets what several goals have in common.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<CrossingViewModel> Crossings { get; private set; } = [];

    /// <summary>Gets between which goals.</summary>
    [ObservableProperty]
    public partial string CrossingsText { get; private set; } = "";

    /// <summary>Gets the steps left to the player, those that wait first.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasHands))]
    public partial IReadOnlyList<QuestHandViewModel> Hands { get; private set; } = [];

    /// <summary>Gets the name of their tab, with how many wait.</summary>
    [ObservableProperty]
    public partial string HandsText { get; private set; } = "";

    /// <summary>Gets whether one was ever left.</summary>
    public bool HasHands => Hands.Count > 0;

    /// <summary>Follows a quest or an achievement, and shows its sheet.</summary>
    /// <param name="source">It, as what would give a Dofus.</param>
    public void Follow(DofusSource source)
    {
        var key = new DofusRowViewModel(source, "", Show).Key;

        if (!_followed.Contains(key))
            Keep([.. _followed, key]);

        ShowTab(GoalsTab.Sheets);

        if (_all.FirstOrDefault(row => row.Key == key) is { } row)
            Show(row);
    }

    /// <summary>Opens a Dofus' sheet: what the search bar does (D820).</summary>
    /// <param name="itemId">The Dofus.</param>
    public void Open(int itemId)
    {
        ShowTab(GoalsTab.Sheets);

        if (_all.FirstOrDefault(row => row.Source.ItemId == itemId) is { } row)
        {
            (OnlyMissing, Query) = (false, "");
            Show(row);
        }
    }

    private static long Surplus(SoulStanding standing, long count)
    {
        return standing is SoulStanding.Given ? count : Math.Max(0, count - 1);
    }

    private static string Names(IEnumerable<string> names)
    {
        var all = names.ToList();

        return string.Join(", ", all.Take(MostNamed)) + (all.Count > MostNamed ? "…" : "");
    }

    private void Keep(List<string> followed)
    {
        _followed.Clear();
        _followed.AddRange(followed);
        _preferences?.RememberGoals(_followed);

        if (!IsAvailable)
            return;

        Read();
        Stand();
        ReadPlay();
    }

    private DofusRowViewModel? GoalOf(string key)
    {
        if (key.Split(':') is not [var kind, var number] || !int.TryParse(number, out var id))
            return null;

        if (kind is "quest" && _tables!.Quests.TryGetQuest(id, out var quest))
            return Goal(new DofusSource(0, 0, id, 0), quest.NameId, quest.Level, "DofusGoalQuest");

        if (kind is not "achievement")
            return null;

        foreach (var achievement in _tables!.QuestAchievements.Achievements.ToArray().Concat(_tables.Achievements.Achievements.ToArray()))
        {
            if (achievement.Id == id)
                return Goal(new DofusSource(0, id, 0, 0), achievement.NameId, achievement.Level, "DofusGoalAchievement");
        }

        return null;
    }

    private DofusRowViewModel Goal(DofusSource source, int nameId, int level, string origin)
    {
        return new DofusRowViewModel(source, Name(nameId, source.QuestId + source.AchievementId), Show)
        {
            LevelText = Localizer.Format("QuestsLevel", level),
            Effects = [Localizer["DofusGoalReward"]],
            Origin = Localizer[origin],
        };
    }

    private void ReadTab()
    {
        if (Tab is GoalsTab.Sheets or GoalsTab.Targets or GoalsTab.ByHand)
            return;

        // Read only while it shows, and again only as something it is drawn from moves.
        var said = (Tab, _said, Counted(), string.Join(' ', _followed), _culture, Character is { } character ? _stables?.Of(character.Bot.Key.AccountId) : null);

        if (Equals(said, _tabSaid))
            return;

        _tabSaid = said;

        if (Tab is GoalsTab.Collections)
            ReadCollections();
        else
            ReadCrossings();
    }

    private void ReadCollections()
    {
        var state = Known(Character?.Bot.State);
        var collections = new List<CollectionViewModel> { DofusCollection(state) };

        if (_harvest is not null)
            collections.Add(SoulsCollection());

        if (_tables!.Mounts.Mounts.Length > 0)
            collections.Add(MountsCollection());

        collections.Add(AchievementsCollection("DofusCollectionMonsters", _tables.Achievements, state));
        collections.Add(AchievementsCollection("DofusCollectionQuests", _tables.QuestAchievements, state));
        Collections = collections;
    }

    private CollectionViewModel CollectionOf(string key, long had, long all, List<string> lines, bool isFragile = false)
    {
        return new CollectionViewModel(Localizer[key], HasCharacter ? $"{had.ToString("N0", _culture)} / {all.ToString("N0", _culture)}" : all.ToString("N0", _culture), all is 0 ? 0 : 100.0 * had / all, lines, isFragile);
    }

    // The cost and the time of what is left as one way: a quest two of them share counts once.
    private bool AddLeft(List<string> lines, List<DofusSource> left, CharacterState? state)
    {
        if (left.Count is 0)
            return false;

        var path = DofusPath.Of(_tables!, _planner!, left, state, DateTimeOffset.UtcNow, _book!.Times);
        var lacks = LacksOf(path.QuestsLeft, state);

        if (path.QuestsLeft.Count > 0)
            lines.Add(Localizer.Plural("DofusCollectionQuestsLeft", path.QuestsLeft.Count));

        lines.Add(Localizer.Format("DofusCollectionTime", TimeText(path, path.Span + lacks.Gathering)));

        if (lacks.Cost > 0)
            lines.Add(Localizer.Format("DofusCollectionCost", lacks.Cost.ToString("N0", _culture)) + (lacks.Unpriced > 0 ? " · " + Localizer.Plural("DofusSummaryUnpriced", lacks.Unpriced) : ""));

        if (lacks.Untimed > 0)
            lines.Add(Localizer.Plural("DofusSummaryUntimed", lacks.Untimed));

        return !path.IsTimeMeasured;
    }

    private CollectionViewModel DofusCollection(CharacterState? state)
    {
        var rows = _all.Where(row => !row.IsGoal).ToList();
        var held = Held(true);
        var lines = new List<string>();
        var doubles = rows.Where(row => held.GetValueOrDefault(row.Source.ItemId) > 1).ToList();

        if (doubles.Count > 0)
            lines.Add(Localizer.Format("DofusCollectionDoubles", doubles.Sum(row => held[row.Source.ItemId] - 1), Names(doubles.Select(row => row.Name))));

        var isFragile = AddLeft(lines, [.. rows.Where(row => !row.IsDone && row.Source.IsKnown && row.Source.QuestId is not SoulHarvest.QuestId).Select(row => row.Source)], state);

        return CollectionOf("DofusCollectionDofus", rows.Count(row => row.IsDone), rows.Count, lines, isFragile);
    }

    private (CharacterState State, Dictionary<int, long> Held) Souls(BotViewModel bot)
    {
        var state = bot.Bot.State;

        return (state, _harvest!.Held(state, _banks is not null && _banks.TryGet(bot.Bot.Key.AccountId, state.ServerId, out var bank) ? bank : null));
    }

    private CollectionViewModel SoulsCollection()
    {
        var asked = _harvest!.Targets.Where(target => target.Stage > 0).ToList();

        if (Character is not { } character)
            return CollectionOf("DofusCollectionSouls", 0, asked.Count, []);

        var (state, held) = Souls(character);
        var standings = asked.ToDictionary(target => target.MonsterId, target => _harvest.StandingOf(target, state, held));
        var lines = new List<string>();
        var given = standings.Values.Count(standing => standing is SoulStanding.Given);
        var doubles = asked.Sum(target => Surplus(standings[target.MonsterId], held.GetValueOrDefault(target.MonsterId)));

        if (given < asked.Count)
            lines.Add(Localizer.Format("DofusCollectionSoulsHeld", given, standings.Values.Count(standing => standing is SoulStanding.Held), standings.Values.Count(standing => standing is SoulStanding.Missing)));

        if (doubles > 0)
            lines.Add(Localizer.Plural("DofusCollectionSoulsDoubles", doubles));

        // What one of the player's own characters holds twice and another lacks, on the same server.
        foreach (var other in _bots.Items.Where(bot => bot.IsConnected && bot != character && bot.Bot.State.ServerId == state.ServerId))
        {
            var (otherState, otherHeld) = Souls(other);

            List<string> Spare(Func<SoulTarget, bool> isSpare, Func<SoulTarget, bool> isLacking)
            {
                return [.. asked.Where(target => isSpare(target) && isLacking(target)).Select(target => Name(target.NameId, target.MonsterId))];
            }

            SoulStanding Theirs(SoulTarget target)
            {
                return _harvest.StandingOf(target, otherState, otherHeld);
            }

            var give = Spare(target => Surplus(standings[target.MonsterId], held.GetValueOrDefault(target.MonsterId)) > 0, target => Theirs(target) is SoulStanding.Missing);
            var take = Spare(target => Surplus(Theirs(target), otherHeld.GetValueOrDefault(target.MonsterId)) > 0, target => standings[target.MonsterId] is SoulStanding.Missing);

            if (give.Count > 0)
                lines.Add(Localizer.Format("DofusCollectionGive", other.Name, give.Count, Names(give)));

            if (take.Count > 0)
                lines.Add(Localizer.Format("DofusCollectionTake", other.Name, take.Count, Names(take)));
        }

        if (given < asked.Count)
            lines.Add(Localizer["DofusCollectionSoulsTime"]);

        return CollectionOf("DofusCollectionSouls", standings.Values.Count(standing => standing is SoulStanding.Given or SoulStanding.Held), asked.Count, lines);
    }

    private CollectionViewModel MountsCollection()
    {
        var stable = Character is { } character ? _stables?.Of(character.Bot.Key.AccountId) : null;
        var mounts = stable?.Mounts.Values.ToList() ?? [];
        var kinds = mounts.Select(mount => mount.ItemId).Distinct().Count();
        List<string> lines = stable is null ? [Localizer[HasCharacter ? "BreedingNothingRead" : "BreedingNobody"]]
            : [Localizer.Format("BreedingOwned", mounts.Count, mounts.Count(mount => mount.IsFertile), mounts.Count(mount => mount.IsSterile), mounts.Count(mount => mount.IsSenile)), .. mounts.Count > kinds ? [Localizer.Plural("DofusCollectionMountsDoubles", mounts.Count - kinds)] : Array.Empty<string>()];

        return CollectionOf("DofusCollectionMounts", kinds, _tables!.Mounts.Mounts.Length, lines);
    }

    private CollectionViewModel AchievementsCollection(string key, AchievementCatalog catalog, CharacterState? state)
    {
        var all = catalog.Achievements.ToArray();
        var left = all.Where(achievement => state?.FinishedAchievements.Contains(achievement.Id) is not true).ToList();
        var lines = new List<string>();
        var isFragile = AddLeft(lines, [.. left.Select(achievement => new DofusSource(0, achievement.Id, 0, 0))], state);

        return CollectionOf(key, all.Length - left.Count, all.Length, lines, isFragile);
    }

    private void ReadCrossings()
    {
        var followed = _all.Where(row => row is { IsFollowed: true, IsDone: false }).ToList();
        var goals = followed.Count > 1 ? followed : [.. _all.Where(row => row is { IsGoal: false, IsDone: false } && row.Source.IsKnown)];
        var held = Held(false);

        CrossingsText = followed.Count > 1 ? Localizer.Format("DofusCommonFollowed", goals.Count) : Localizer.Format("DofusCommonAll", goals.Count);
        Crossings =
        [
            .. QuestCrossing.Of(_tables!, _planner!, [.. goals.Select(PathOf)], Known(Character?.Bot.State)).Select(crossing => new CrossingViewModel(
                crossing.Kind is QuestCrossingKind.Item ? _icons?.Item(crossing.Id) : null,
                crossing.Kind switch
                {
                    QuestCrossingKind.Quest => QuestName(crossing.Id),
                    QuestCrossingKind.Dungeon => _tables!.Dungeons.TryGetDungeon(crossing.Id, out var dungeon) ? Name(dungeon.NameId, dungeon.Id) : $"#{crossing.Id}",
                    _ => _names!.Item(crossing.Id),
                },
                crossing.Kind switch
                {
                    QuestCrossingKind.Quest => Localizer["DofusCommonQuest"],
                    QuestCrossingKind.Dungeon => Localizer["DofusCommonDungeon"],
                    _ => Localizer.Format("DofusCommonItem", Math.Min(crossing.Count, held.GetValueOrDefault(crossing.Id)).ToString("N0", _culture), crossing.Count.ToString("N0", _culture)),
                },
                string.Join(", ", crossing.Goals.Select(goal => goals[goal].Name)),
                Localizer.Plural("DofusCommonGoals", crossing.Goals.Length))),
        ];
    }

    private void ReadHands()
    {
        _says ??= new GameTextFormatter(Localizer, _services!.GetService<D3B.Data.World.GameWorld>(), _texts, _tables);

        foreach (var bot in _bots.Items.Where(bot => bot.IsConnected))
            _book!.Hands.Follow(bot.Bot.State, _tables!.Quests, DateTimeOffset.UtcNow);

        var said = (_book!.Hands.All, _culture, string.Join(' ', _bots.Items.Select(bot => (bot.Bot.Key, bot.IsConnected, bot.IsActivityRunning))));

        if (Equals(said, _handsSaid))
            return;

        _handsSaid = said;

        var all = _book.Hands.All.Values.ToList();

        Hands = [.. all.Where(hand => hand.IsOpen).OrderByDescending(hand => hand.At).Concat(all.Where(hand => !hand.IsOpen).OrderByDescending(hand => hand.DoneAt).Take(MostDone)).Select(HandOf)];
        HandsText = all.Count(hand => hand.IsOpen) is > 0 and var open ? Localizer.Format("DofusTabByHandCount", open) : Localizer["DofusTabByHand"];
    }

    private QuestHandViewModel HandOf(QuestHand hand)
    {
        var todo = Localizer["QuestHintTake"];

        if (_tables!.Quests.TryGetQuest(hand.QuestId, out var quest))
        {
            foreach (var objective in _tables.Quests.ObjectivesOf(quest))
            {
                if (objective.Id == hand.ObjectiveId)
                    todo = _words!.Step(objective);
            }
        }

        var bot = BotOf(hand);
        var canResume = bot is { IsActivityRunning: false } || bot?.Bot.Activity?.Activity.Played is QuestActivity;

        return new QuestHandViewModel(hand, FinishHand, Resume)
        {
            Quest = QuestName(hand.QuestId),
            Todo = todo,
            Reason = _says!.Say(hand.Reason),
            When = Localizer.Format(hand.IsOpen ? "DofusHandSince" : "DofusHandDone", hand.Name, (hand.DoneAt ?? hand.At).ToLocalTime().ToString("g", _culture)),
            CanResume = canResume,
            ResumeTip = canResume ? Localizer["DofusHandResumeTip"] : bot is null ? Localizer.Format("DofusHandOffline", hand.Name) : Localizer.Format("QuestsPlayBusy", bot.Name),
        };
    }

    private BotViewModel? BotOf(QuestHand hand)
    {
        return _bots.Items.FirstOrDefault(bot => bot.IsConnected && bot.Bot.Key == hand.Character);
    }

    private void FinishHand(QuestHand hand)
    {
        _book!.Hands.Done(hand.Character, hand.QuestId, DateTimeOffset.UtcNow, objective => objective == hand.ObjectiveId);

        // The run that set the quest aside takes it up again.
        if (BotOf(hand)?.Bot.Activity?.Activity.Played is QuestActivity activity)
            activity.Retry(hand.QuestId);

        ReadHands();
    }

    private void Resume(QuestHand hand)
    {
        if (BotOf(hand) is not { } bot)
            return;

        if (bot.Bot.Activity?.Activity.Played is QuestActivity activity && bot.IsActivityRunning)
            activity.Retry(hand.QuestId);
        else
            Play(bot, QuestName(hand.QuestId), QuestsModule.ActivityId, new QuestSettings { Mode = QuestMode.Chosen, Quests = [hand.QuestId], WhenBlocked = QuestBlocking.Wait, StartUnled = true });

        ReadHands();
    }

    [RelayCommand]
    private void ShowTab(GoalsTab tab)
    {
        Tab = tab;

        if (IsAvailable)
            ReadTab();
    }

    /// <summary>Follows the goal shown, or no longer.</summary>
    [RelayCommand]
    private void ToggleFollow()
    {
        if (Selected is not { } row)
            return;

        Keep(_followed.Contains(row.Key) ? [.. _followed.Where(key => key != row.Key)] : [.. _followed, row.Key]);
    }
}
