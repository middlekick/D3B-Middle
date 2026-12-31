using System.Text.Json;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace D3B.Storage.Runs;

/// <summary>Writes a run's items, professions and reasons as JSON in their columns, and compares them by what they hold (D146, D673).</summary>
internal static class RunJson
{
    /// <summary>Gets the comparer of a run's items.</summary>
    public static ValueComparer<Dictionary<int, long>> ItemsComparer { get; } = new(
        (left, right) => Write(left) == Write(right),
        items => Write(items).GetHashCode(StringComparison.Ordinal),
        items => ReadItems(Write(items)));

    /// <summary>Gets the comparer of a run's professions.</summary>
    public static ValueComparer<List<RunJob>> JobsComparer { get; } = new(
        (left, right) => Write(left) == Write(right),
        jobs => Write(jobs).GetHashCode(StringComparison.Ordinal),
        jobs => ReadJobs(Write(jobs)));

    /// <summary>Gets the comparer of what a run said of its end.</summary>
    public static ValueComparer<List<RunReason>> ReasonsComparer { get; } = new(
        (left, right) => Write(left) == Write(right),
        reasons => Write(reasons).GetHashCode(StringComparison.Ordinal),
        reasons => ReadReasons(Write(reasons)));

    public static ValueComparer<List<RunMark>> MarksComparer { get; } = new(
        (left, right) => Write(left) == Write(right),
        marks => Write(marks).GetHashCode(StringComparison.Ordinal),
        marks => ReadMarks(Write(marks)));

    public static string Write(Dictionary<int, long>? items)
    {
        return JsonSerializer.Serialize(items ?? []);
    }

    public static string Write(List<RunJob>? jobs)
    {
        return JsonSerializer.Serialize(jobs ?? []);
    }

    public static string Write(List<RunReason>? reasons)
    {
        return JsonSerializer.Serialize(reasons ?? []);
    }

    public static string Write(RunReason? reason)
    {
        return JsonSerializer.Serialize(reason);
    }

    public static RunReason? ReadReason(string json)
    {
        return JsonSerializer.Deserialize<RunReason>(json);
    }

    public static string Write(List<RunMark>? marks)
    {
        return JsonSerializer.Serialize(marks ?? []);
    }

    public static List<RunMark> ReadMarks(string json)
    {
        return JsonSerializer.Deserialize<List<RunMark>>(json) ?? [];
    }

    public static Dictionary<int, long> ReadItems(string json)
    {
        return JsonSerializer.Deserialize<Dictionary<int, long>>(json) ?? [];
    }

    public static List<RunJob> ReadJobs(string json)
    {
        return JsonSerializer.Deserialize<List<RunJob>>(json) ?? [];
    }

    public static List<RunReason> ReadReasons(string json)
    {
        return JsonSerializer.Deserialize<List<RunReason>>(json) ?? [];
    }
}
