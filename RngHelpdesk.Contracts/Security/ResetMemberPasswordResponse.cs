namespace RngHelpdesk.Contracts.Security;

/// <summary>
/// The member's new temporary password. Shown to staff once; the member must change it at their
/// next sign-in.
/// </summary>
public sealed record ResetMemberPasswordResponse(string TemporaryPassword);
