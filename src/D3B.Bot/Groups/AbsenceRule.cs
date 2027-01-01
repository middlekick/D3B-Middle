namespace D3B.Bot.Groups;

/// <summary>What a master does of a follower missing for five minutes (D490, D801).</summary>
public enum AbsenceRule
{
    /// <summary>It goes on without it, and waits for it again once it is back.</summary>
    GoOn,

    /// <summary>It keeps waiting, as long as it takes.</summary>
    Wait,

    /// <summary>The whole group stops, saying who was missing.</summary>
    Stop,
}
