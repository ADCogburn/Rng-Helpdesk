using System.Text.RegularExpressions;

namespace RngHelpdesk.Operations.Events;

public static partial class WomMetrics
{
    /// <summary>"Tombs of Amascut: Expert" becomes <c>tombs_of_amascut_expert</c>, the id Wise Old Man uses.</summary>
    public static string Normalize(string metric)
    {
        var lower = metric.Trim().ToLowerInvariant().Replace("'", "");
        return NonAlphanumeric().Replace(lower, "_").Trim('_');
    }

    /// <summary>Wise Old Man treats case, spaces, hyphens and underscores in a name as the same.</summary>
    public static string NormalizeUsername(string name) =>
        name.Trim().ToLowerInvariant().Replace('-', ' ').Replace('_', ' ');

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NonAlphanumeric();
}
