namespace RngHelpdesk.Infrastructure.Persistence.Contexts;

internal sealed class AuthUserRow
{
    public long UserId { get; set; }

    /// <summary>The member's sign-in name, as they chose it.</summary>
    public string Username { get; set; } = default!;

    /// <summary><see cref="Security.SignInNameRules.Normalize"/> of <see cref="Username"/>; unique.</summary>
    public string NormalizedUsername { get; set; } = default!;

    public string PasswordHash { get; set; } = default!;
    public bool MustChangePassword { get; set; }
}

/// <summary>One change of a member's sign-in name (ADR 0008).</summary>
internal sealed class SignInNameChangeRow
{
    public long Id { get; set; }
    public long UserId { get; set; }
    public string OldUsername { get; set; } = default!;
    public string NormalizedOldUsername { get; set; } = default!;
    public string NewUsername { get; set; } = default!;
    public long ChangedByUserId { get; set; }
    public DateTime ChangedUtc { get; set; }
}
