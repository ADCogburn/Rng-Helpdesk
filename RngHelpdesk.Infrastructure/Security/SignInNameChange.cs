namespace RngHelpdesk.Infrastructure.Security;

/// <summary>One change of a member's sign-in name, as kept in the credential store (ADR 0008).</summary>
public sealed record SignInNameChange(
    string OldSignInName,
    string NewSignInName,
    ulong ChangedByUserId,
    DateTimeOffset ChangedAt);

public enum SignInNameChangeOutcome
{
    Changed,
    Unchanged,
    Taken,
    NotFound
}
