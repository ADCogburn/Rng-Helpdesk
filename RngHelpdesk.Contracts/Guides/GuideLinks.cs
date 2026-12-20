using System.Text.RegularExpressions;

namespace RngHelpdesk.Contracts.Guides;

/// <summary>
/// The <c>[[Name]]</c> and <c>[[Name|shown text]]</c> links in a page's markdown. Mirrored in
/// <c>web/src/lib/wikiLinks.ts</c>; links inside code spans and fenced code are ignored.
/// </summary>
public static partial class GuideLinks
{
    [GeneratedRegex(@"```[\s\S]*?```|`[^`\n]*`|\[\[([^\[\]|\r\n]+)(?:\|[^\[\]\r\n]*)?\]\]")]
    private static partial Regex Pattern();

    /// <summary>The key a name is matched by: trimmed, lower-cased (same rule as page names).</summary>
    public static string Normalize(string name) => name.Trim().ToLowerInvariant();

    /// <summary>The distinct normalized targets of every <c>[[ ]]</c> link in the body.</summary>
    public static IReadOnlyList<string> Extract(string body) =>
        Pattern().Matches(body)
            .Where(m => m.Groups[1].Success)
            .Select(m => Normalize(m.Groups[1].Value))
            .Where(n => n.Length is > 0 and <= GuideLimits.MaxNameLength)
            .Distinct()
            .ToList();
}
