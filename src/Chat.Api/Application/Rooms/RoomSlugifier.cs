using System.Text.RegularExpressions;

namespace Chat.Api.Application.Rooms;

public static partial class RoomSlugifier
{
    public const int MaxSlugLength = 64;

    public static bool TrySlugify(string name, out string slug)
    {
        slug = "";

        if (string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        var s = name.Trim().ToLowerInvariant();

        // whitespace/underscore => dash
        s = WhitespaceOrUnderscore().Replace(s, "-");
        // drop invalid chars
        s = InvalidChars().Replace(s, "");
        // collapse dashes
        s = MultiDash().Replace(s, "-").Trim('-');

        if (string.IsNullOrWhiteSpace(s))
        {
            return false;
        }

        if (s.Length > MaxSlugLength)
        {
            s = s[..MaxSlugLength].Trim('-');
        }

        if (string.IsNullOrWhiteSpace(s))
        {
            return false;
        }

        slug = s;
        return true;
    }

    [GeneratedRegex(@"[\s_]+", RegexOptions.Compiled)]
    private static partial Regex WhitespaceOrUnderscore();

    [GeneratedRegex(@"[^a-z0-9-]", RegexOptions.Compiled)]
    private static partial Regex InvalidChars();

    [GeneratedRegex(@"-+", RegexOptions.Compiled)]
    private static partial Regex MultiDash();
}


