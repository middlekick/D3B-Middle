using System.Collections.Immutable;
using D3B.Bot.Activities;
using D3B.Bot.Characters;
using D3B.Bot.Fights;
using D3B.Bot.Localization;
using D3B.Bot.Runtime;
using D3B.Data.Dungeons;

namespace D3B.Bot.Dungeons;

/// <summary>Writes the tries of a dungeons' activity as they go, so that a cut loses nothing (D774).</summary>
internal sealed class DungeonDiary
{
    private readonly DungeonCatalog _dungeons;
    private readonly Bots? _bots;
    private BotActor? _bot;
    private DungeonPass? _pass;
    private ImmutableDictionary<int, long> _souls = ImmutableDictionary<int, long>.Empty;
    private ImmutableDictionary<int, long> _held = ImmutableDictionary<int, long>.Empty;

    // The try as it began or was taken up: what the character's state says is counted from there.
    private DungeonPass? _base;
    private Func<int, bool> _isSpent = _ => false;
    private int _achievements;

    /// <summary>Initializes a new instance of the <see cref="DungeonDiary"/> class.</summary>
    /// <param name="dungeons">The game's dungeons.</param>
    /// <param name="bots">The host's bots, which tell the group's size.</param>
    public DungeonDiary(DungeonCatalog dungeons, Bots? bots)
    {
        _dungeons = dungeons;
        _bots = bots;
    }

    private static ImmutableDictionary<int, long> SoulsOf(CharacterState state)
    {
        return state.Inventory.Values.SelectMany(stack => stack.Souls.Select(monster => (Monster: monster, stack.Quantity)))
            .GroupBy(soul => soul.Monster)
            .ToImmutableDictionary(group => group.Key, group => group.Sum(soul => (long)soul.Quantity));
    }

    private static ImmutableDictionary<int, long> CountOf(CharacterState state, Func<int, bool> counts)
    {
        return state.Inventory.Values.Where(stack => counts(stack.ItemId)).GroupBy(stack => stack.ItemId).ToImmutableDictionary(group => group.Key, group => group.Sum(stack => (long)stack.Quantity));
    }

    // What one count holds more than another.
    private static ImmutableDictionary<int, long> More(ImmutableDictionary<int, long> now, ImmutableDictionary<int, long> before)
    {
        return now.Select(pair => KeyValuePair.Create(pair.Key, pair.Value - before.GetValueOrDefault(pair.Key))).Where(pair => pair.Value > 0).ToImmutableDictionary();
    }

    private static ImmutableDictionary<int, long> Sum(ImmutableDictionary<int, long> held, IEnumerable<KeyValuePair<int, long>> added)
    {
        return held.SetItems(added.Select(pair => KeyValuePair.Create(pair.Key, pair.Value + held.GetValueOrDefault(pair.Key))));
    }

    /// <summary>Begins a try at the door gone through.</summary>
    /// <param name="bot">The character.</param>
    /// <param name="dungeon">The dungeon.</param>
    /// <param name="before">Its state before the keeper let it in, the key still held.</param>
    /// <param name="since">When it asked to enter.</param>
    public void Enter(BotActor bot, Dungeon dungeon, CharacterState before, DateTimeOffset since)
    {
        _bot = bot;

        Look(NewPass(dungeon, since) with { IsWhole = true }, dungeon, before);
        Follow();
    }

    /// <summary>Takes up a try, the character found in one of the dungeon's rooms.</summary>
    /// <param name="bot">The character.</param>
    /// <param name="dungeon">The dungeon.</param>
    public void TakeUp(BotActor bot, Dungeon dungeon)
    {
        if (_pass?.DungeonId == dungeon.Id)
            return;

        var now = bot.Time.GetUtcNow();

        _bot = bot;
        Look(bot.Passes.LeftOpen(bot.Key, dungeon.Id, now) is { } open ? open with { End = DungeonPassEnd.Open, Reason = null, StoppedOn = null } : NewPass(dungeon, now), dungeon, bot.State);
        Follow();
    }

    /// <summary>Says a door was not gone through.</summary>
    /// <param name="bot">The character.</param>
    /// <param name="dungeon">The dungeon.</param>
    /// <param name="why">What kept it shut.</param>
    public void Shut(BotActor bot, Dungeon dungeon, ActivityException why)
    {
        _bot = bot;
        bot.Passes.Note(NewPass(dungeon, bot.Time.GetUtcNow()) with { End = DungeonPassEnd.Door, IsWhole = true, StoppedOn = bot.State.MapId, Reason = why.Reason });
    }

    /// <summary>Reads what the character spent, captured and achieved since the try began.</summary>
    public void Follow()
    {
        if (_pass is not { } pass || _base is not { } began || _bot is not { } bot)
            return;

        var captured = More(SoulsOf(bot.State), _souls);

        // The most seen gone: a key the dungeon gives back does not hide the one it took.
        var spent = Sum(began.Spent, More(_held, CountOf(bot.State, _isSpent))).Where(pair => pair.Value > pass.Spent.GetValueOrDefault(pair.Key));

        Write(pass with
        {
            Spent = pass.Spent.SetItems(spent),
            Souls = Sum(began.Souls, captured),
            SoulItems = [.. pass.SoulItems.Union(bot.State.Inventory.Values.Where(stack => stack.Souls.Any(captured.ContainsKey)).Select(stack => stack.ItemId)).Order()],
            Achievements = began.Achievements + Math.Max(0, bot.State.FinishedAchievements.Count - _achievements),
        });
    }

    /// <summary>Counts a fight.</summary>
    /// <param name="end">How it ended.</param>
    public void Fought(FightEnd end)
    {
        if (_pass is { } pass)
        {
            Write(pass with
            {
                Fights = pass.Fights + 1,
                Kamas = pass.Kamas + end.Kamas,
                Experience = pass.Experience + end.Experience,
                Items = Sum(pass.Items, end.Items.Select(pair => KeyValuePair.Create(pair.Key, (long)pair.Value))),
            });
        }
    }

    /// <summary>Counts a room won.</summary>
    public void Won()
    {
        if (_pass is { } pass)
            Write(pass with { Won = Math.Min(pass.Won + 1, Math.Max(pass.Rooms, 1)) });
    }

    /// <summary>Counts a journey between two rooms that failed.</summary>
    public void Detoured()
    {
        if (_pass is { } pass)
            Write(pass with { Detours = pass.Detours + 1 });
    }

    /// <summary>Ends the try.</summary>
    /// <param name="end">How.</param>
    /// <param name="why">Why, for one that was not gone through.</param>
    public void End(DungeonPassEnd end, GameText? why = null)
    {
        if (_pass is not { } pass || _bot is not { } bot)
            return;

        if (end is DungeonPassEnd.Done)
        {
            Follow();
            pass = _pass;
        }

        Write(pass with { End = end, Reason = why, StoppedOn = end is DungeonPassEnd.Done ? null : bot.State.MapId });
        _pass = null;
    }

    private bool IsKey(Dungeon dungeon, int itemId)
    {
        foreach (var required in _dungeons.ObjectsOf(dungeon))
        {
            if (required.ItemId == itemId)
                return true;
        }

        return false;
    }

    private DungeonPass NewPass(Dungeon dungeon, DateTimeOffset at)
    {
        return new DungeonPass(Guid.NewGuid(), _bot!.Key, _bot.State.ServerId, dungeon.Id, at)
        {
            Rooms = _dungeons.RoomsOf(dungeon).Length,
            Party = 1 + (_bots?.Groups.FollowersOf(_bot.Key).Count(follower => follower.IsConnected) ?? 0),
        };
    }

    private void Look(DungeonPass pass, Dungeon dungeon, CharacterState state)
    {
        _pass = _base = pass;
        _isSpent = item => IsKey(dungeon, item) || SoulCapture.Stones.ContainsKey(item);
        _souls = SoulsOf(state);
        _held = CountOf(state, _isSpent);
        _achievements = state.FinishedAchievements.Count;
    }

    private void Write(DungeonPass pass)
    {
        _pass = pass = pass with { LastAt = _bot!.Time.GetUtcNow() };
        _bot.Passes.Note(pass);
    }
}
