using System.Globalization;
using Microsoft.Extensions.Configuration;

namespace D3B.Bot.Activities;

/// <summary>How a run restarts an activity whose profile asks it, once it failed or made no progress a while (D519).</summary>
/// <remarks>
/// Measured (D481, D484): the server closes a connection 30 minutes after the bot's last request. A run that made no progress for
/// <see cref="NoProgress"/>, then waits the longest delay before its restart, still sends a request within 18 minutes.
/// </remarks>
public sealed record ActivityRestarts
{
    /// <summary>The setting naming how many failures of the same cause make a run give up (D768).</summary>
    public const string SameCauseKey = "Restarts:SameCause";

    /// <summary>The failures of the same cause a run gives up at when nothing says otherwise.</summary>
    public const int DefaultSameCause = 3;

    /// <summary>The fewest failures of the same cause a run may give up at: once restarted, it met it again.</summary>
    public const int LeastSameCause = 2;

    /// <summary>The most failures of the same cause a run may give up at: the restarts an hour allows end it first past them.</summary>
    public const int MostSameCause = 7;

    /// <summary>Gets the restarts D3B makes.</summary>
    public static ActivityRestarts Default { get; } = new();

    /// <summary>Gets how long a run may go with no map changed, no fight begun and no pod gained or banked before it is taken for stuck.</summary>
    public TimeSpan NoProgress { get; init; } = TimeSpan.FromMinutes(10);

    /// <summary>Gets how long the run waits before its first restart of the hour, doubled for each next one.</summary>
    public TimeSpan FirstDelay { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>Gets the longest the run waits before a restart.</summary>
    public TimeSpan LongestDelay { get; init; } = TimeSpan.FromMinutes(8);

    /// <summary>Gets how many restarts an hour the run makes at most: one more failure, and it ends.</summary>
    public int MostPerHour { get; init; } = 6;

    /// <summary>Gets at how many failures of the same cause, with nothing fought or gathered between, the run gives up what it does: the next step of its sequence is played, or the run ends (D768).</summary>
    public int SameCause { get; init; } = DefaultSameCause;

    /// <summary>Gets how often the run looks whether its activity made progress.</summary>
    public TimeSpan LookEvery { get; init; } = TimeSpan.FromSeconds(15);

    /// <summary>Reads the restarts from the host's configuration.</summary>
    /// <param name="configuration">The configuration.</param>
    /// <returns>The restarts, those of <see cref="Default"/> but for what the configuration names.</returns>
    /// <exception cref="InvalidOperationException">The failures named are no number from <see cref="LeastSameCause"/> to <see cref="MostSameCause"/>.</exception>
    public static ActivityRestarts Read(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        if (configuration[SameCauseKey] is not { Length: > 0 } text)
            return Default;

        return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var times) && times is >= LeastSameCause and <= MostSameCause
            ? Default with { SameCause = times }
            : throw new InvalidOperationException(string.Create(CultureInfo.InvariantCulture, $"{SameCauseKey} is '{text}', which is not a number from {LeastSameCause} to {MostSameCause}."));
    }

    /// <summary>Gets the configuration these restarts read back from: a value left as the default is not set.</summary>
    /// <returns>Each setting, with no value for one left as the default.</returns>
    public IReadOnlyDictionary<string, string?> ToConfiguration()
    {
        return new Dictionary<string, string?> { [SameCauseKey] = SameCause is DefaultSameCause ? null : SameCause.ToString(CultureInfo.InvariantCulture) };
    }

    /// <summary>Gets how long the run waits before a restart.</summary>
    /// <param name="restart">The restart's number in the last hour, from 1.</param>
    /// <returns>The first delay, doubled for each restart before it in the hour, the longest at most.</returns>
    public TimeSpan DelayOf(int restart)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(restart, 1);

        var delay = FirstDelay;

        for (var doubled = 1; doubled < restart && delay < LongestDelay; doubled++)
            delay += delay;

        return delay < LongestDelay ? delay : LongestDelay;
    }
}
