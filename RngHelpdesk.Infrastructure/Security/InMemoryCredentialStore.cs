namespace RngHelpdesk.Infrastructure.Security;

public sealed class InMemoryCredentialStore : ICredentialStore
{
    // Keyed by SignInNameRules.Normalize, so lookups and uniqueness ignore case.
    private readonly Dictionary<string, ulong> _usernameIndex = new(StringComparer.Ordinal);
    private readonly Dictionary<ulong, CredentialRecord> _credentials = new();
    private readonly List<(ulong UserId, SignInNameChange Change)> _signInNameChanges = new();

    public Task<(string Username, string TemporaryPassword)> CreateTemporaryCredentialsAsync(
        ulong userId,
        string preferredUsername,
        CancellationToken ct = default)
    {
        var username = GenerateUniqueUsername(preferredUsername);
        var password = CredentialGenerator.GenerateTemporaryPassword();

        _credentials[userId] = new CredentialRecord(
            UserId: userId,
            Username: username,
            PasswordHash: BCrypt.Net.BCrypt.HashPassword(password),
            MustChangePassword: true);

        _usernameIndex[SignInNameRules.Normalize(username)] = userId;

        return Task.FromResult((username, password));
    }

    public Task SeedCredentialsAsync(
        ulong userId,
        string username,
        string password,
        bool mustChangePassword = false,
        CancellationToken ct = default)
    {
        if (_credentials.TryGetValue(userId, out var existing))
            _usernameIndex.Remove(SignInNameRules.Normalize(existing.Username));

        _credentials[userId] = new CredentialRecord(
            UserId: userId,
            Username: username,
            PasswordHash: BCrypt.Net.BCrypt.HashPassword(password),
            MustChangePassword: mustChangePassword);

        _usernameIndex[SignInNameRules.Normalize(username)] = userId;

        return Task.CompletedTask;
    }

    public Task<AuthenticatedUser?> ValidateCredentialsAsync(
        string username,
        string password,
        CancellationToken ct = default)
    {
        if (!_usernameIndex.TryGetValue(SignInNameRules.Normalize(username), out var userId))
            return Task.FromResult<AuthenticatedUser?>(null);

        if (!_credentials.TryGetValue(userId, out var user))
            return Task.FromResult<AuthenticatedUser?>(null);

        if (!BCrypt.Net.BCrypt.Verify(password, user.PasswordHash))
            return Task.FromResult<AuthenticatedUser?>(null);

        return Task.FromResult<AuthenticatedUser?>(new AuthenticatedUser(
            UserId: user.UserId,
            Username: user.Username,
            MustChangePassword: user.MustChangePassword));
    }

    public Task ChangePasswordAsync(
        ulong userId,
        string newPassword,
        CancellationToken ct = default)
    {
        if (!_credentials.TryGetValue(userId, out var user))
            throw new InvalidOperationException("User not found.");

        _credentials[userId] = user with
        {
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(newPassword),
            MustChangePassword = false
        };

        return Task.CompletedTask;
    }

    public Task<string?> ResetPasswordAsync(ulong userId, CancellationToken ct = default)
    {
        if (!_credentials.TryGetValue(userId, out var user))
            return Task.FromResult<string?>(null);

        var password = CredentialGenerator.GenerateTemporaryPassword();
        _credentials[userId] = user with
        {
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(password),
            MustChangePassword = true
        };

        return Task.FromResult<string?>(password);
    }

    public Task<bool> VerifyPasswordAsync(ulong userId, string password, CancellationToken ct = default)
        => Task.FromResult(
            _credentials.TryGetValue(userId, out var user)
            && BCrypt.Net.BCrypt.Verify(password, user.PasswordHash));

    public Task<string?> GetSignInNameAsync(ulong userId, CancellationToken ct = default)
        => Task.FromResult(_credentials.TryGetValue(userId, out var user) ? user.Username : null);

    public Task<SignInNameChangeOutcome> ChangeSignInNameAsync(
        ulong userId,
        string newSignInName,
        ulong actingUserId,
        CancellationToken ct = default)
    {
        if (!_credentials.TryGetValue(userId, out var user))
            return Task.FromResult(SignInNameChangeOutcome.NotFound);

        var newName = newSignInName.Trim();

        if (newName == user.Username)
            return Task.FromResult(SignInNameChangeOutcome.Unchanged);

        var newKey = SignInNameRules.Normalize(newName);

        if (_usernameIndex.TryGetValue(newKey, out var holder) && holder != userId)
            return Task.FromResult(SignInNameChangeOutcome.Taken);

        _usernameIndex.Remove(SignInNameRules.Normalize(user.Username));
        _usernameIndex[newKey] = userId;
        _credentials[userId] = user with { Username = newName };
        _signInNameChanges.Add((userId, new SignInNameChange(
            OldSignInName: user.Username,
            NewSignInName: newName,
            ChangedByUserId: actingUserId,
            ChangedAt: DateTimeOffset.UtcNow)));

        return Task.FromResult(SignInNameChangeOutcome.Changed);
    }

    public Task<IReadOnlyList<SignInNameChange>> GetSignInNameHistoryAsync(ulong userId, CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<SignInNameChange>>(_signInNameChanges
            .Where(x => x.UserId == userId)
            .Select(x => x.Change)
            .Reverse() // recorded oldest first; reversing keeps same-instant changes in order
            .ToList());

    public Task<bool> WasSignInNameChangedSinceAsync(
        string signInName,
        string password,
        DateTimeOffset since,
        CancellationToken ct = default)
    {
        var key = SignInNameRules.Normalize(signInName);

        var previousHolders = _signInNameChanges
            .Where(x => x.Change.ChangedAt >= since && SignInNameRules.Normalize(x.Change.OldSignInName) == key)
            .Select(x => x.UserId)
            .Distinct();

        return Task.FromResult(previousHolders.Any(id =>
            _credentials.TryGetValue(id, out var user) && BCrypt.Net.BCrypt.Verify(password, user.PasswordHash)));
    }

    private string GenerateUniqueUsername(string preferredUsername)
    {
        preferredUsername = CredentialGenerator.NormalizeUsername(preferredUsername);

        if (!_usernameIndex.ContainsKey(SignInNameRules.Normalize(preferredUsername)))
            return preferredUsername;

        var suffix = 2;

        while (_usernameIndex.ContainsKey(SignInNameRules.Normalize($"{preferredUsername}_{suffix}")))
        {
            suffix++;
        }

        return $"{preferredUsername}_{suffix}";
    }
}
