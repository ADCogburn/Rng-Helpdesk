namespace RngHelpdesk.Contracts.Security;

/// <summary>A member's sign-in name and its changes, newest first. Staff only; never public.</summary>
public sealed class GetMemberSignInNameResponse
{
    public ulong UserId { get; init; }
    public string SignInName { get; init; } = string.Empty;
    public IReadOnlyList<SignInNameChangeItem> History { get; init; } = [];
}
