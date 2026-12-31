using System.Text.Json.Serialization;

namespace D3B.Storage.Runs;

/// <summary>What a run had brought by a time, noted as each hour begins: a run over midnight is told apart by it (D738).</summary>
/// <param name="At">When.</param>
/// <param name="Kamas">The kamas of its fights by then.</param>
/// <param name="Experience">The experience of its fights by then.</param>
/// <param name="Won">The fights won by then.</param>
/// <param name="Lost">The fights lost by then.</param>
/// <param name="Deaths">The fights ended dead by then.</param>
/// <param name="Items">The items brought by then, by item.</param>
public sealed record RunMark(DateTimeOffset At, long Kamas, long Experience, int Won, int Lost, int Deaths, Dictionary<int, long> Items)
{
    /// <summary>Gets the kamas received beside the fights', less what playing cost, by then (D742).</summary>
    public long Aside { get; init; }

    /// <summary>Gets the kamas it had brought, its costs taken off.</summary>
    [JsonIgnore]
    public long Net => Kamas + Aside;
}
