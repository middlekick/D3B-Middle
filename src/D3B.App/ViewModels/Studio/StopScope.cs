namespace D3B.App.ViewModels.Studio;

/// <summary>Who a planned stop stops (D796).</summary>
internal enum StopScope
{
    /// <summary>One character.</summary>
    Character = 0,

    /// <summary>The character and the party it is in.</summary>
    Team = 1,

    /// <summary>Every character; the app goes on.</summary>
    Everyone = 2,

    /// <summary>Every character, then the app closes.</summary>
    App = 3,

    /// <summary>Every character, then the computer is shut down.</summary>
    Computer = 4,
}
