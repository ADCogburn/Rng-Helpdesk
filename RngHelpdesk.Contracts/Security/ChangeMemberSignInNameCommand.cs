namespace RngHelpdesk.Contracts.Security;

/// <summary>Staff changing another member's sign-in name; the target must rank below them.</summary>
public sealed record ChangeMemberSignInNameCommand(
    ulong ActingUserId,
    ulong TargetUserId,
    string NewSignInName);
