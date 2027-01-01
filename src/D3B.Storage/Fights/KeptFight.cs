using System.Text.Json;
using D3B.Bot.Fights;

namespace D3B.Storage.Fights;

/// <summary>A fight told in detail, kept: a defeat, or a dungeon's (D803).</summary>
public sealed class KeptFight
{
    /// <summary>Gets its id.</summary>
    public Guid Id { get; init; }

    /// <summary>Gets when it ended.</summary>
    public DateTimeOffset At { get; init; }

    /// <summary>Gets whether it was lost: a fight won is forgotten after a month.</summary>
    public bool IsLost { get; init; }

    /// <summary>Gets what the server told of it, as JSON: read whole, never searched in.</summary>
    public string Report { get; init; } = "";

    /// <summary>Gives the row that keeps a fight.</summary>
    /// <param name="report">The fight.</param>
    /// <returns>The row.</returns>
    public static KeptFight Of(FightReport report)
    {
        ArgumentNullException.ThrowIfNull(report);

        return new KeptFight { Id = report.Id, At = report.At, IsLost = report.IsLost, Report = JsonSerializer.Serialize(report) };
    }

    /// <summary>Gives the fight the row keeps.</summary>
    /// <returns>The fight, or null when the row says none.</returns>
    public FightReport? ToReport()
    {
        return JsonSerializer.Deserialize<FightReport>(Report);
    }
}
