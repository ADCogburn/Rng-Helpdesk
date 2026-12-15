using System.Text.RegularExpressions;

namespace RngHelpdesk.Operations.Dink;

public static partial class DinkTypeName
{
    /// <summary>Dink types are upper-case words like LOOT or PLAYER_KILL. Returns null when invalid.</summary>
    public static string? Normalize(string? type)
    {
        var upper = type?.Trim().ToUpperInvariant();
        return upper is not null && TypePattern().IsMatch(upper) ? upper : null;
    }

    [GeneratedRegex("^[A-Z0-9_]{1,50}$")]
    private static partial Regex TypePattern();
}
