using System.Text.RegularExpressions;

namespace RngHelpdesk.Infrastructure.Security;

/// <summary>
/// The format a member-chosen sign-in name must meet (CONTEXT.md, "Sign-in name"). Names the
/// system generates at member creation are not held to these rules.
/// </summary>
public static partial class SignInNameRules
{
    public const int MinLength = 3;
    public const int MaxLength = 24;

    /// <summary>
    /// How long signing in with a sign-in name the member has given up still tells them it changed,
    /// rather than reporting incorrect credentials.
    /// </summary>
    public static readonly TimeSpan ChangedRecentlyWindow = TimeSpan.FromDays(30);

    [GeneratedRegex("^[A-Za-z0-9 _.-]+$")]
    private static partial Regex AllowedCharacters();

    /// <summary>Returns an error message, or null when the (trimmed) name is valid.</summary>
    public static string? Validate(string? signInName)
    {
        var trimmed = signInName?.Trim() ?? string.Empty;

        if (trimmed.Length == 0)
            return "Sign-in name is required.";

        if (trimmed.Length is < MinLength or > MaxLength)
            return $"Sign-in name must be {MinLength}-{MaxLength} characters.";

        if (!AllowedCharacters().IsMatch(trimmed))
            return "Sign-in name can only use letters, numbers, spaces, underscores, hyphens and full stops.";

        return null;
    }

    /// <summary>
    /// The form two sign-in names are compared in: they are the same name when they differ only
    /// in case.
    /// </summary>
    public static string Normalize(string signInName) => signInName.Trim().ToUpperInvariant();
}
