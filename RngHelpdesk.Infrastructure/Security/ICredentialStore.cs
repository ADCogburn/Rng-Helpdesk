namespace RngHelpdesk.Infrastructure.Security;

public interface ICredentialStore
{
    Task<(string Username, string TemporaryPassword)> CreateTemporaryCredentialsAsync(
        ulong userId,
        string preferredUsername,
        CancellationToken ct = default);

    Task SeedCredentialsAsync(
        ulong userId,
        string username,
        string password,
        bool mustChangePassword = false,
        CancellationToken ct = default);

    Task<AuthenticatedUser?> ValidateCredentialsAsync(
        string username,
        string password,
        CancellationToken ct = default);

    Task ChangePasswordAsync(
        ulong userId,
        string newPassword,
        CancellationToken ct = default);

    /// <summary>
    /// Replaces the member's password with a new temporary one and requires them to change it at
    /// their next sign-in. Leaves the sign-in name untouched. Returns the temporary password, or
    /// null when the member has no credentials.
    /// </summary>
    Task<string?> ResetPasswordAsync(
        ulong userId,
        CancellationToken ct = default);

    /// <summary>True when <paramref name="password"/> is the member's current password.</summary>
    Task<bool> VerifyPasswordAsync(
        ulong userId,
        string password,
        CancellationToken ct = default);

    /// <summary>The member's current sign-in name, or null if they have no credentials.</summary>
    Task<string?> GetSignInNameAsync(
        ulong userId,
        CancellationToken ct = default);

    /// <summary>
    /// Changes the member's sign-in name and records the change, in one write. The name is
    /// trimmed but otherwise stored as given; callers validate its format first
    /// (<see cref="SignInNameRules"/>). Leaves the password untouched.
    /// </summary>
    Task<SignInNameChangeOutcome> ChangeSignInNameAsync(
        ulong userId,
        string newSignInName,
        ulong actingUserId,
        CancellationToken ct = default);

    /// <summary>The member's sign-in name changes, newest first.</summary>
    Task<IReadOnlyList<SignInNameChange>> GetSignInNameHistoryAsync(
        ulong userId,
        CancellationToken ct = default);

    /// <summary>
    /// True when <paramref name="signInName"/> was given up by a member at or after
    /// <paramref name="since"/> and <paramref name="password"/> is that member's current password.
    /// Backs the login page's "changed recently" message.
    /// </summary>
    Task<bool> WasSignInNameChangedSinceAsync(
        string signInName,
        string password,
        DateTimeOffset since,
        CancellationToken ct = default);
}
