using D3B.Bot.Characters;
using D3B.Bot.Fights;
using D3B.Bot.Runtime;

namespace D3B.Studio.Behaviors;

/// <summary>What a behavior's conditions read: the character's state and what the bot knows beside it (D298).</summary>
/// <param name="State">The character's state.</param>
/// <param name="IsConnected">Whether a game connection plays the character.</param>
/// <param name="FightsEnded">How many fights the bot saw end, so that two views tell a fight ended between them.</param>
/// <param name="LastFightEnd">How the last fight the bot saw end ended for the character, if one did.</param>
/// <param name="Now">The time, by the bot's clock.</param>
/// <param name="Started">When the behavior's run started, by the bot's clock.</param>
public sealed record BehaviorView(CharacterState State, bool IsConnected, int FightsEnded, FightEnd? LastFightEnd, DateTimeOffset Now, DateTimeOffset Started)
{
    /// <summary>Gets how many fights were won since the run started, or since the step of a list it is read for did (D793).</summary>
    public int Won { get; init; }

    /// <summary>Gets how many fights were lost since.</summary>
    public int Lost { get; init; }

    /// <summary>Gets how long the run has gone on.</summary>
    public TimeSpan RunTime => Now - Started;

    internal static BehaviorView Of(BotActor bot, CharacterState state, DateTimeOffset started)
    {
        var fights = bot.Activity?.Fights;

        return new BehaviorView(state, bot.IsConnected, bot.LastEndedFight, bot.LastFightEnd, bot.Time.GetUtcNow(), started) { Won = fights?.Won ?? 0, Lost = fights?.Lost ?? 0 };
    }

    /// <summary>Gets the view as a step of a list reads it, its time and its fights counted from its beginning (D793).</summary>
    /// <param name="from">The view as the step began.</param>
    /// <returns>The view.</returns>
    internal BehaviorView Since(BehaviorView from)
    {
        return this with { Started = from.Now, Won = Won - from.Won, Lost = Lost - from.Lost };
    }
}
