using System.Globalization;

namespace Bot.Worker.Stock;

public static class StooqCsvParser
{
    // Expected columns: Symbol,Date,Time,Open,High,Low,Close,Volume
    public static bool TryParse(string csv, out DateTime quoteAtUtc, out decimal close, out string? error)
    {
        quoteAtUtc = DateTime.UtcNow;
        close = 0;
        error = null;

        if (string.IsNullOrWhiteSpace(csv))
        {
            error = "Empty quote response.";
            return false;
        }

        var lines = csv.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (lines.Length < 2)
        {
            error = "Invalid quote CSV.";
            return false;
        }

        var header = lines[0].Split(',', StringSplitOptions.TrimEntries);
        var row = lines[1].Split(',', StringSplitOptions.TrimEntries);
        if (row.Length < 7)
        {
            error = "Invalid quote CSV row.";
            return false;
        }

        var dateStr = row.ElementAtOrDefault(1) ?? "";
        var timeStr = row.ElementAtOrDefault(2) ?? "";
        var closeStr = row.ElementAtOrDefault(6) ?? "";

        if (string.Equals(closeStr, "N/D", StringComparison.OrdinalIgnoreCase))
        {
            error = "Invalid stock code or quote not available.";
            return false;
        }

        if (!decimal.TryParse(closeStr, NumberStyles.Number, CultureInfo.InvariantCulture, out close))
        {
            error = "Invalid quote price.";
            return false;
        }

        // Parse timestamp (assume UTC; Stooq doesn't specify timezone in CSV).
        if (DateTime.TryParseExact(
                $"{dateStr} {timeStr}",
                "yyyy-MM-dd HH:mm:ss",
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out var dt) ||
            DateTime.TryParseExact(
                dateStr,
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out dt))
        {
            quoteAtUtc = DateTime.SpecifyKind(dt, DateTimeKind.Utc);
        }

        return true;
    }
}


