using System.Text.RegularExpressions;

namespace RngHelpdesk.Api.Discord.Applications;

/// <summary>Parses the RSN lines of an application.</summary>
public static partial class ApplicationRsns
{
    public const int MaxCount = 10;

    [GeneratedRegex("^[A-Za-z0-9 _-]{1,12}$")]
    private static partial Regex Valid();

    /// <summary>One name per line, trimmed, blanks dropped, duplicates (ignoring case) dropped.</summary>
    public static IReadOnlyList<string> Parse(string? text) =>
        (text ?? "").Split(['\n', '\r'], StringSplitOptions.RemoveEmptyEntries)
            .Select(l => l.Trim())
            .Where(l => l.Length > 0)
            .DistinctBy(l => l.ToLowerInvariant())
            .ToList();

    public static bool IsValidFormat(string rsn) => Valid().IsMatch(rsn) && rsn.Trim() == rsn;
}
