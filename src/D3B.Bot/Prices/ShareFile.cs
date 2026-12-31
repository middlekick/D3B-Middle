using System.Text.Json;
using D3B.Bot.Smithmagic;

namespace D3B.Bot.Prices;

/// <summary>What a player gives another in a file: the prices read in the auction houses, and the coefficients items were crushed at (D720).</summary>
/// <remarks>
/// No account, character nor map: a game server, an item, a lot, a price, a date. What others gave is never given again, or one
/// reading would come back as several sources. A file read is not trusted: whatever is no price is left out.
/// </remarks>
/// <param name="Format">The format, <see cref="FormatVersion"/>.</param>
/// <param name="Prices">The prices.</param>
/// <param name="Crushes">The coefficients.</param>
public sealed record ShareFile(int Format, IReadOnlyList<PriceEntry> Prices, IReadOnlyList<CrushEntry> Crushes)
{
    /// <summary>The format written, the only one read.</summary>
    public const int FormatVersion = 1;

    /// <summary>The largest file read, in bytes: every item of ten servers holds in it.</summary>
    public const long MostBytes = 32 * 1024 * 1024;

    /// <summary>How long a coefficient is worth giving, in days: it moves with each item crushed.</summary>
    public const int CrushDays = 30;

    private const long MostPrice = 1_000_000_000_000;
    private const double MostPercent = 10_000;

    private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web);

    /// <summary>Gathers what the player may give.</summary>
    /// <param name="prices">The prices.</param>
    /// <param name="crushes">The items crushed.</param>
    /// <param name="now">The time.</param>
    /// <returns>The file, empty when nothing was read lately on a known server.</returns>
    public static ShareFile Of(PriceBook prices, CrushBook crushes, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(prices);
        ArgumentNullException.ThrowIfNull(crushes);

        return new ShareFile(
            FormatVersion,
            [
                .. prices.Readings()
                    .Where(read => now - read.Price.ReadAt < TimeSpan.FromDays(PriceBook.MarketDays))
                    .SelectMany(read => read.Price.Lots.Zip(MarketPrice.Sizes).Where(lot => lot.First > 0).Select(lot => new PriceEntry(read.Server, read.ItemId, lot.Second, lot.First, Hour(read.Price.ReadAt)))),
            ],
            [
                .. crushes.All
                    .Where(crush => crush.ServerId is not 0 && crush.Percent is not null && now - crush.At < TimeSpan.FromDays(CrushDays))
                    .GroupBy(crush => (crush.ServerId, crush.ItemId))
                    .Select(group => group.MaxBy(crush => crush.At)!)
                    .Select(crush => new CrushEntry(crush.ServerId, crush.ItemId, Math.Round(crush.Percent!.Value, 1), Hour(crush.At))),
            ]);
    }

    /// <summary>Reads a file, leaving out what is no price, too old, or of a day to come.</summary>
    /// <param name="bytes">The file.</param>
    /// <param name="now">The time.</param>
    /// <returns>What it gives, or <see langword="null"/> when it is no such file.</returns>
    public static ShareFile? Read(ReadOnlySpan<byte> bytes, DateTimeOffset now)
    {
        if (bytes.Length > MostBytes)
            return null;

        try
        {
            if (JsonSerializer.Deserialize<ShareFile>(bytes, _json) is not { Format: FormatVersion } read)
                return null;

            return read with
            {
                Prices = [.. (read.Prices ?? []).Where(entry => entry is { Server: > 0, Item: > 0, Price: > 0 and <= MostPrice } && MarketPrice.Sizes.Contains(entry.Lot) && IsLate(entry.Date, now, PriceBook.MarketDays))],
                Crushes = [.. (read.Crushes ?? []).Where(entry => entry is { Server: > 0, Item: > 0, Percent: > 0 and <= MostPercent } && IsLate(entry.Date, now, CrushDays))],
            };
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Writes the file.</summary>
    /// <returns>Its bytes.</returns>
    public byte[] Write()
    {
        return JsonSerializer.SerializeToUtf8Bytes(this, _json);
    }

    private static bool IsLate(DateTimeOffset date, DateTimeOffset now, int days)
    {
        return date <= now.AddHours(1) && now - date < TimeSpan.FromDays(days);
    }

    private static DateTimeOffset Hour(DateTimeOffset date)
    {
        var utc = date.ToUniversalTime();

        return new DateTimeOffset(utc.Year, utc.Month, utc.Day, utc.Hour, 0, 0, TimeSpan.Zero);
    }
}
