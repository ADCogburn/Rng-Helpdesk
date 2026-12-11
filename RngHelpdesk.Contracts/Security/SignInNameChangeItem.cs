namespace RngHelpdesk.Contracts.Security;

public sealed class SignInNameChangeItem
{
    public string OldSignInName { get; init; } = string.Empty;
    public string NewSignInName { get; init; } = string.Empty;
    public ulong ChangedByUserId { get; init; }

    /// <summary>The changer's Discord username, or null if they are no longer known.</summary>
    public string? ChangedByName { get; init; }

    public DateTimeOffset ChangedAt { get; init; }
}
