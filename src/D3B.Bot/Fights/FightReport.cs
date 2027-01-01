using System.Collections.Immutable;
using D3B.Bot.Characters;
using D3B.Protocol.Game;

namespace D3B.Bot.Fights;

/// <summary>What the server told of a fight, kept of the defeats and of the dungeons' fights alone (D803).</summary>
/// <param name="Id">Its id.</param>
/// <param name="Character">The character that fought it.</param>
/// <param name="ServerId">The character's server.</param>
/// <param name="At">When it ended.</param>
/// <param name="Outcome">How it ended for the character.</param>
public sealed record FightReport(Guid Id, CharacterKey Character, int ServerId, DateTimeOffset At, FightOutcome Outcome)
{
    /// <summary>Gets the fight's number on its map, or null when the server did not tell it: two bots of one fight have the same.</summary>
    public int? FightId { get; init; }

    /// <summary>Gets the map it was fought from, or null when unknown.</summary>
    public long? MapId { get; init; }

    /// <summary>Gets the dungeon whose room it was fought in, or null outside.</summary>
    public int? DungeonId { get; init; }

    /// <summary>Gets the round it ended at.</summary>
    public int Rounds { get; init; }

    /// <summary>Gets how long it lasted, or null when the bot did not see it begin.</summary>
    public TimeSpan? Lasted { get; init; }

    /// <summary>Gets whether D3B played it, or the player's hand did.</summary>
    public bool IsPlayed { get; init; }

    /// <summary>Gets the life the character began with, or null when the bot did not see it begin.</summary>
    public int? LifeAtStart { get; init; }

    /// <summary>Gets the whole life the character began with, or null when the bot did not see it begin.</summary>
    public int? MaxLifeAtStart { get; init; }

    /// <summary>Gets the character's team, without its summons.</summary>
    public ImmutableArray<FightReportAlly> Allies { get; init; } = [];

    /// <summary>Gets the other team as the fight ended, without its summons.</summary>
    public ImmutableArray<FightReportFoe> Foes { get; init; } = [];

    /// <summary>Gets what the team lost, added up by round, striker and target.</summary>
    public ImmutableArray<FightReportLoss> Losses { get; init; } = [];

    /// <summary>Gets the character's spells the server had not given back as the fight ended, each with its rounds left.</summary>
    public ImmutableSortedDictionary<int, int> Waiting { get; init; } = ImmutableSortedDictionary<int, int>.Empty;

    /// <summary>Gets whether it was lost.</summary>
    public bool IsLost => Outcome is FightOutcome.Lost;

    /// <summary>Gets what the character itself lost.</summary>
    public int Taken => Losses.Where(loss => loss.TargetId == Character.CharacterId).Sum(loss => loss.Loss);

    /// <summary>Tells a fight that just ended.</summary>
    /// <param name="character">The character that fought it.</param>
    /// <param name="serverId">The character's server.</param>
    /// <param name="fight">The fight, ended.</param>
    /// <param name="at">When it ended.</param>
    /// <returns>What the server told of it, or null when it says nothing of how it ended for the character.</returns>
    public static FightReport? Of(CharacterKey character, int serverId, FightState fight, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(fight);

        if (fight.End is not { } end)
            return null;

        var died = fight.Deaths.GroupBy(death => death.FighterId).ToDictionary(group => group.Key, group => group.Last().Round);
        var own = fight.Fighters.GetValueOrDefault(character.CharacterId);

        return new FightReport(Guid.NewGuid(), character, serverId, at, end.Outcome)
        {
            FightId = fight.FightId,
            MapId = fight.FromMapId,
            Rounds = fight.Round,
            LifeAtStart = fight.LifeAtStart,
            MaxLifeAtStart = fight.MaxLifeAtStart,
            Allies =
            [
                .. fight.Fighters.Values.Where(fighter => fighter.Team == fight.Team && fighter.SummonerId is null).Select(fighter => new FightReportAlly(fighter.Id, fighter.MonsterId, fighter.MaxLife)
                {
                    DiedOn = !fighter.IsAlive && died.TryGetValue(fighter.Id, out var round) ? round : null,
                    KilledBy = fighter.IsAlive ? null : MonsterOf(fight, fight.Blows.FindLast(blow => blow.TargetId == fighter.Id).SourceId),
                }),
            ],
            Foes = [.. fight.Fighters.Values.Where(fighter => fighter.Team != fight.Team && fighter.SummonerId is null).Select(fighter => new FightReportFoe(fighter.MonsterId, fighter.IsAlive, fighter.Life, fighter.MaxLife))],
            Losses = [.. fight.Blows.GroupBy(blow => (blow.Round, Monster: MonsterOf(fight, blow.SourceId), blow.TargetId)).Select(group => new FightReportLoss(group.Key.Round, group.Key.Monster, group.Key.TargetId, group.Sum(blow => blow.Loss)))],
            Waiting = own is null ? ImmutableSortedDictionary<int, int>.Empty : own.Cooldowns.RemoveRange(own.Cooldowns.Where(spell => spell.Value <= 0 || !fight.Spells.ContainsKey(spell.Key)).Select(spell => spell.Key)),
        };
    }

    // A blow of a summon, a monster's too, is its own: what to kill first is named as it stands on the map.
    private static int? MonsterOf(FightState fight, long fighterId)
    {
        return fight.Fighters.GetValueOrDefault(fighterId)?.MonsterId;
    }
}
