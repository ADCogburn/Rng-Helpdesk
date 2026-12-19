namespace RngHelpdesk.Contracts.Security;

/// <summary>
/// The outcome of a reset. The member is DMed the temporary password; <see cref="TemporaryPassword"/> is
/// only set (shown to staff once) when that DM could not be delivered. The member must change it at
/// their next sign-in.
/// </summary>
public sealed record ResetMemberPasswordResponse(string? TemporaryPassword, string SignInName = "", bool DirectMessageSent = false);
