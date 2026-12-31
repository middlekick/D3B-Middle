using System.Collections.Immutable;
using D3B.Bot.Activities;
using D3B.Bot.Banks;
using D3B.Bot.Dungeons;
using D3B.Bot.Fighting;
using D3B.Bot.Inventory;
using D3B.Bot.Localization;
using D3B.Bot.Movement;
using D3B.Bot.Runtime;
using D3B.Data.Dungeons;
using D3B.Data.Quests;
using D3B.Engine.Criteria;

namespace D3B.Bot.Quests;

/// <content>What it fights and gathers for: the monsters sought, the dungeons gone through, the items dropped.</content>
public sealed partial class QuestActivity
{
    private async Task HuntAsync(BotContext context, Quest quest, QuestObjective objective, QuestAttempt attempt, int prey, IReadOnlyList<IReadOnlySet<long>> places, CancellationToken cancellationToken)
    {
        var name = GameTextValue.Named(_tables.Monsters.TryGetMonster(prey, out var monster) ? monster.NameId : 0);
        var lairs = _planner.LairsOf(prey);

        // One the quest places on a map of its own is met there, though others of its kind live elsewhere.
        if (lairs.Count is 0 || (objective.MapId > 0 && !attempt.IsHunted))
        {
            if (lairs.Count is 0 && _planner.DungeonOf(prey) is { } id && _tables.Dungeons.TryGetDungeon(id, out var dungeon))
            {
                await DelveAsync(context, quest, objective, attempt, dungeon, cancellationToken).ConfigureAwait(false);

                return;
            }

            // A quest's own monster lives nowhere the client says: it stands where the guide leads, or someone there sends it. It is
            // attacked there and then: many stand in rooms the hunts keep out of.
            if (attempt.Attacks < MostAttacks && context.State.MonsterGroups.Values.Any(group => MapFight.Allows(group, [prey], 1, int.MaxValue)))
            {
                Publish(GameText.Of(QuestTexts.Text("DoingHunt"), NameOf(quest), name));

                if (await RestAsync(context, cancellationToken).ConfigureAwait(false))
                    return;

                attempt.Attacks++;
                await MapFight.FightAsync(context, [prey], 1, int.MaxValue, cancellationToken).ConfigureAwait(false);

                return;
            }

            await TryPlaceAsync(context, quest, objective, attempt, places, cancellationToken).ConfigureAwait(false);

            return;
        }

        if (attempt.Hunt is null)
        {
            attempt.HuntSince = context.Time.GetUtcNow();
            attempt.Hunt = HuntFor([prey], lairs, objective.Kind is QuestObjectiveKind.BeatAtOnce ? Math.Clamp(objective.Detail, 1, 8) : 1);
        }

        Publish(GameText.Of(QuestTexts.Text("DoingHunt"), NameOf(quest), name));

        if (!await StepHuntAsync(context, attempt, attempt.Hunt, cancellationToken).ConfigureAwait(false))
            Shut(objective.Id, GameText.Of(QuestTexts.Text("AsideNotFound"), NameOf(quest), name));
    }

    // True while the character eats or regains its life before a fight no other activity prepares.
    private async Task<bool> RestAsync(BotContext context, CancellationToken cancellationToken)
    {
        var state = context.State;

        if (!_settings.Heal || context.Life is not { } life || state.MaxLife is not { } most || life * 100L >= (long)most * _settings.HealBelow)
            return false;

        if (Food.StackToEat(state, _settings.Food, _tables.Items, ImmutableHashSet<int>.Empty) is { } food && await context.UseObjectsAsync(food.Uid, food.Quantity, cancellationToken).ConfigureAwait(false) is ObjectUseOutcome.Used)
            await Task.Delay(context.Delays.Display, context.Time, cancellationToken).ConfigureAwait(false);
        else
            await context.WaitUntilAsync(_ => false, _restStep, cancellationToken).ConfigureAwait(false);

        return true;
    }

    // The dungeon's own activity goes to its door, through its rooms and out again (D663): one run, tried again after one loss.
    private async Task DelveAsync(BotContext context, Quest quest, QuestObjective objective, QuestAttempt attempt, Dungeon dungeon, CancellationToken cancellationToken)
    {
        var name = GameTextValue.Named(dungeon.NameId);

        Publish(GameText.Of(QuestTexts.Text("DoingDungeon"), NameOf(quest), name));

        if (_delve is null)
        {
            if (!DungeonActivity.CarriesKey(context.State, _tables.Dungeons, dungeon) && await FetchKeyAsync(context, quest, attempt, dungeon, cancellationToken).ConfigureAwait(false))
                return;

            Volatile.Write(ref _delve, new DungeonActivity(
                new DungeonSettings
                {
                    Dungeons = [dungeon.Id],
                    Runs = 1,
                    LifeShare = _settings.Heal ? Math.Max(_settings.HealBelow, new DungeonSettings().LifeShare) : 1,
                    UseZaaps = _settings.UseZaaps,
                    GoOnFull = true,
                    Challenges = _settings.Challenges,
                    ChosenChallenges = _settings.ChosenChallenges,
                    IgnoreSummons = _settings.IgnoreSummons,
                    Placement = _settings.Placement,
                    RestartAfterFailure = false,
                },
                _tables,
                _banking));
        }

        try
        {
            if (await _delve!.StepAsync(context, cancellationToken).ConfigureAwait(false))
                return;

            // Gone through, and the quest asks for it still: a monster that was not there, tried once more.
            Volatile.Write(ref _delve, null);

            if (++attempt.Runs >= MostLost)
                Shut(objective.Id, GameText.Of(QuestTexts.Text("AsideDungeon"), NameOf(quest), name));
        }
        catch (ActivityException exception)
        {
            Volatile.Write(ref _delve, null);

            if (exception.Reason is { } reason)
                Note(reason);

            if (DungeonActivity.CarriesKey(context.State, _tables.Dungeons, dungeon))
            {
                Shut(objective.Id, GameText.Of(QuestTexts.Text("AsideDungeon"), NameOf(quest), name));
            }
            else
            {
                Shut(objective.Id, GameText.Of(QuestTexts.Text("AsideNoKey"), NameOf(quest), name));
                _until[objective.Id] = state => DungeonActivity.CarriesKey(state, _tables.Dungeons, dungeon);
            }
        }
    }

    private async Task<bool> FetchKeyAsync(BotContext context, Quest quest, QuestAttempt attempt, Dungeon dungeon, CancellationToken cancellationToken)
    {
        foreach (var key in _tables.Dungeons.ObjectsOf(dungeon).ToArray())
        {
            if (Carried(context.State, key.ItemId) >= key.Quantity)
                continue;

            if ((attempt.Fetched.Add(key.ItemId) && await FetchAsync(context, key.ItemId, key.Quantity, cancellationToken).ConfigureAwait(false))
                || await SupplyAsync(context, quest, attempt, key.ItemId, key.Quantity, null, cancellationToken).ConfigureAwait(false))
            {
                return true;
            }
        }

        return false;
    }

    private async Task LeaveDungeonAsync(BotContext context, CancellationToken cancellationToken)
    {
        try
        {
            if (!await _delve!.StepAsync(context, cancellationToken).ConfigureAwait(false))
                Volatile.Write(ref _delve, null);
        }
        catch (ActivityException exception)
        {
            Volatile.Write(ref _delve, null);

            if (exception.Reason is { } reason)
                Note(reason);
        }
    }

    private FightActivity HuntFor(IReadOnlyList<int> monsters, IReadOnlyList<int> subAreas, int least)
    {
        return new FightActivity(
            new FightSettings
            {
                Mode = FightMode.Chosen,
                Monsters = monsters,
                LeastMonsters = least,
                Place = FightPlace.Chosen,
                SubAreas = subAreas,
                IsolatedMaps = true,
                Heal = _settings.Heal,
                HealBelow = _settings.HealBelow,
                Food = _settings.Food,
                UseZaaps = _settings.UseZaaps,
                GoOnFull = true,
                Challenges = _settings.Challenges,
                IgnoreSummons = _settings.IgnoreSummons,
                Placement = _settings.Placement,
            },
            _world,
            _tables,
            banking: _banking);
    }

    // False once the hunt lasted too long with nothing, or cannot go on.
    private async Task<bool> StepHuntAsync(BotContext context, QuestAttempt attempt, FightActivity hunt, CancellationToken cancellationToken)
    {
        if (context.Time.GetUtcNow() - attempt.HuntSince > TimeSpan.FromMinutes(_settings.HuntMinutes))
            return false;

        try
        {
            await hunt.StepAsync(context, cancellationToken).ConfigureAwait(false);
        }
        catch (ActivityException)
        {
            return false;
        }

        return true;
    }

    // Brings together what the quest's NPCs ask for and the bags lack, before going to them (D649): from the bank when it holds it
    // all, else from the monsters that drop it. False when nothing is missing, or nothing more can be had.
    private async Task<bool> GatherAsync(BotContext context, Quest quest, QuestAttempt attempt, CancellationToken cancellationToken)
    {
        var missing = new List<QuestObjective>();

        foreach (var objective in _quests.ObjectivesOf(quest))
        {
            if (objective.TakesItems && !_shut.ContainsKey(objective.Id) && IsActive(context.State, quest.Id, objective.Id) && Usable(context, objective.Detail) < objective.Count)
                missing.Add(objective);
        }

        if (missing.Count is 0)
            return false;

        // What the owner protects is not handed over, however much of it is held (D750).
        if (missing.FindAll(objective => context.Guard.IsProtected(context.State, objective.Detail)) is { Count: > 0 } kept)
        {
            foreach (var objective in kept)
            {
                Shut(objective.Id, GameText.Of(QuestTexts.Text("AsideProtected"), NameOf(quest), GameTextValue.Item(objective.Detail)));
                _until[objective.Id] = state => !context.Guard.IsProtected(state, objective.Detail);
            }

            return true;
        }

        if (missing.Find(objective => _tables.Items.IsDeposited(objective.Detail) && !attempt.Fetched.Contains(objective.Detail)) is { Id: > 0 } banked)
        {
            attempt.Fetched.Add(banked.Detail);
            Publish(GameText.Of(QuestTexts.Text("DoingFetch"), NameOf(quest), GameTextValue.Item(banked.Detail)));

            if (await FetchAsync(context, banked.Detail, banked.Count, cancellationToken).ConfigureAwait(false))
                return true;
        }

        foreach (var objective in missing)
        {
            if (await SupplyAsync(context, quest, attempt, objective.Detail, objective.Count, null, cancellationToken).ConfigureAwait(false))
                return true;
        }

        var held = missing.Sum(objective => Usable(context, objective.Detail));
        var sought = missing.ConvertAll(objective => objective.Detail);

        if (held > attempt.Gathered)
            attempt.HuntSince = context.Time.GetUtcNow();

        attempt.Gathered = held;

        // Drawn again as each item is complete, for the monsters of those left.
        if (attempt.Hunt is null || !attempt.Sought.SequenceEqual(sought))
        {
            attempt.HuntSince = context.Time.GetUtcNow();
            attempt.Sought = sought;
            attempt.Hunt = HuntOf(context, missing);
        }

        var next = missing[0];

        Publish(GameText.Of(QuestTexts.Text("DoingGather"), NameOf(quest), GameTextValue.Number(Usable(context, next.Detail)), GameTextValue.Number(next.Count), GameTextValue.Item(next.Detail)));

        if (attempt.Hunt is { } hunt && await StepHuntAsync(context, attempt, hunt, cancellationToken).ConfigureAwait(false))
            return true;

        foreach (var objective in missing.Where(objective => attempt.Hunt is null || DroppersOf(context, objective.Detail).Count > 0))
        {
            Shut(objective.Id, GameText.Of(QuestTexts.Text("AsideMissing"), NameOf(quest), GameTextValue.Number(objective.Count - Usable(context, objective.Detail)), GameTextValue.Item(objective.Detail)));
            _until[objective.Id] = state => Carried(state, objective.Detail) >= objective.Count;
        }

        return true;
    }

    // The hunt for what drops items, in the best place in reach; null when nothing the character may fight drops any (D649).
    private FightActivity? HuntOf(BotContext context, List<QuestObjective> missing)
    {
        var state = context.State;
        var now = context.Time.GetUtcNow();
        var lacking = missing.GroupBy(objective => objective.Detail).ToDictionary(item => item.Key, item => item.Max(objective => objective.Count) - Usable(context, item.Key));

        // A dungeon's sub-area ranks first for its monsters, and holds no group to attack: measured, the Kankreblath's hideout for Cindy Cah's quest.
        var ranking = DropPlanner.Rank(new FightSettings(), _world.Atlas, _world.Graph, _tables.Monsters, _tables.Drops, FactsOf(context), state.IsSubscribedAt(now), lacking, DropOdds.ProspectingOf(state))
            .Where(place => !_tables.Dungeons.SubAreas.Span.Contains(place.SubAreaId))
            .ToList();

        if (ranking.Count is 0)
            return null;

        var drawn = PlaceRotation.Draw(ranking, [ranking[0].SubAreaId], 1, SubAreaReach.Of(context, _world.Atlas), Random.Shared);

        return HuntFor([.. lacking.Keys.SelectMany(item => DroppersOf(context, item)).Distinct()], drawn.Count > 0 ? [.. drawn] : [ranking[0].SubAreaId], 1);
    }

    // The monsters that drop an item as the quests stand: most quests' items drop only while their objective is under way.
    private List<int> DroppersOf(BotContext context, int itemId)
    {
        var facts = FactsOf(context) with { MapId = null, SubAreaId = null, AreaId = null };

        return [.. _tables.Drops.DropsOfItem(itemId).Where(drop => _tables.Drops.CriterionOf(drop) is not { } text || Criterion.Parse(text).Evaluate(facts) is not CriterionAnswer.False).Select(drop => drop.MonsterId).Distinct()];
    }
}
