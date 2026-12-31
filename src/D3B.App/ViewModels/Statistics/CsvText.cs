using System.Globalization;
using System.Text;

namespace D3B.App.ViewModels.Statistics;

/// <summary>Writes rows a spreadsheet opens as they are (D745).</summary>
/// <remarks>Semicolons and a byte order mark: what Excel expects where the comma is the decimal sign. Numbers are written without spaces.</remarks>
internal static class CsvText
{
    /// <summary>Writes rows.</summary>
    /// <param name="rows">The rows, their headers first.</param>
    /// <returns>The file's content.</returns>
    public static byte[] Write(IEnumerable<IReadOnlyList<object?>> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);

        var text = new StringBuilder();

        foreach (var row in rows)
            text.AppendJoin(';', row.Select(Cell)).Append("\r\n");

        return [.. Encoding.UTF8.Preamble, .. Encoding.UTF8.GetBytes(text.ToString())];
    }

    private static string Cell(object? value)
    {
        switch (value)
        {
            case null:
                return "";
            case DateTimeOffset at:
                return at.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            case string text:
                // A name that begins so would be run as a formula.
                if (text.Length > 0 && text[0] is '=' or '+' or '-' or '@' or '\t' or '\r')
                    text = "'" + text;

                return text.AsSpan().ContainsAny(";\"\r\n") ? $"\"{text.Replace("\"", "\"\"", StringComparison.Ordinal)}\"" : text;
            case IFormattable number:
                return number.ToString(null, CultureInfo.InvariantCulture);
            default:
                return value.ToString() ?? "";
        }
    }
}
