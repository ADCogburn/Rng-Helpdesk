namespace RngHelpdesk.Contracts.Security;

/// <summary>A member changing their own sign-in name; they must re-enter their password.</summary>
public sealed record ChangeOwnSignInNameCommand(
    ulong UserId,
    string CurrentPassword,
    string NewSignInName);
