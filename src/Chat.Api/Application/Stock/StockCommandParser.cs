using System.Text.RegularExpressions;

namespace Chat.Api.Application.Stock;

public static partial class StockCommandParser
{
    private const int MaxLen = 20;

    [GeneratedRegex(@"^/stock=(?<code>[a-zA-Z0-9._-]{1,20})$", RegexOptions.Compiled)]
    private static partial Regex StockRegex();

    public static bool TryParse(string input, out string normalizedCode)
    {
        normalizedCode = "";
        if (string.IsNullOrWhiteSpace(input))
        {
            return false;
        }

        var trimmed = input.Trim();
        if (trimmed.Length > "/stock=".Length + MaxLen)
        {
            return false;
        }

        var m = StockRegex().Match(trimmed);
        if (!m.Success)
        {
            return false;
        }

        normalizedCode = m.Groups["code"].Value.Trim().ToUpperInvariant();
        return true;
    }
}


