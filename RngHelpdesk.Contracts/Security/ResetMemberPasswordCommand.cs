namespace RngHelpdesk.Contracts.Security;

/// <summary>Staff resetting another member's password; the target must rank below them.</summary>
public sealed record ResetMemberPasswordCommand(
    ulong ActingUserId,
    ulong TargetUserId);
