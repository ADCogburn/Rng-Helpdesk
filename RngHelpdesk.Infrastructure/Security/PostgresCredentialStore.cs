using Microsoft.EntityFrameworkCore;
using Npgsql;
using RngHelpdesk.Infrastructure.Persistence.Contexts;

namespace RngHelpdesk.Infrastructure.Security;

public sealed class PostgresCredentialStore : ICredentialStore
{
    private readonly AppDbContext _db;

    public PostgresCredentialStore(AppDbContext db)
    {
        _db = db;
    }

    public async Task<(string Username, string TemporaryPassword)> CreateTemporaryCredentialsAsync(
        ulong userId,
        string preferredUsername,
        CancellationToken ct = default)
    {
        var username = await GenerateUniqueUsernameAsync(preferredUsername, ct);
        var password = CredentialGenerator.GenerateTemporaryPassword();

        _db.Set<AuthUserRow>().Add(new AuthUserRow
        {
            Username = username,
            NormalizedUsername = SignInNameRules.Normalize(username),
            UserId = (long)userId,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(password),
            MustChangePassword = true
        });

        await _db.SaveChangesAsync(ct);

        return (username, password);
    }

    public async Task SeedCredentialsAsync(
        ulong userId,
        string username,
        string password,
        bool mustChangePassword = false,
        CancellationToken ct = default)
    {
        var row = await FindAsync(userId, ct);

        if (row is null)
        {
            _db.Set<AuthUserRow>().Add(new AuthUserRow
            {
                Username = username,
                NormalizedUsername = SignInNameRules.Normalize(username),
                UserId = (long)userId,
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(password),
                MustChangePassword = mustChangePassword
            });
        }
        else
        {
            row.Username = username;
            row.NormalizedUsername = SignInNameRules.Normalize(username);
            row.PasswordHash = BCrypt.Net.BCrypt.HashPassword(password);
            row.MustChangePassword = mustChangePassword;
        }

        await _db.SaveChangesAsync(ct);
    }

    public async Task<AuthenticatedUser?> ValidateCredentialsAsync(
        string username,
        string password,
        CancellationToken ct = default)
    {
        var normalized = SignInNameRules.Normalize(username);
        var row = await _db.Set<AuthUserRow>().SingleOrDefaultAsync(x => x.NormalizedUsername == normalized, ct);

        if (row is null || !BCrypt.Net.BCrypt.Verify(password, row.PasswordHash))
            return null;

        return new AuthenticatedUser(
            UserId: (ulong)row.UserId,
            Username: row.Username,
            MustChangePassword: row.MustChangePassword);
    }

    public async Task ChangePasswordAsync(
        ulong userId,
        string newPassword,
        CancellationToken ct = default)
    {
        var row = await FindAsync(userId, ct)
            ?? throw new InvalidOperationException("User not found.");

        row.PasswordHash = BCrypt.Net.BCrypt.HashPassword(newPassword);
        row.MustChangePassword = false;

        await _db.SaveChangesAsync(ct);
    }

    public async Task<string?> ResetPasswordAsync(ulong userId, CancellationToken ct = default)
    {
        var row = await FindAsync(userId, ct);

        if (row is null)
            return null;

        var password = CredentialGenerator.GenerateTemporaryPassword();
        row.PasswordHash = BCrypt.Net.BCrypt.HashPassword(password);
        row.MustChangePassword = true;

        await _db.SaveChangesAsync(ct);

        return password;
    }

    public async Task<bool> VerifyPasswordAsync(ulong userId, string password, CancellationToken ct = default)
    {
        var row = await FindAsync(userId, ct);

        return row is not null && BCrypt.Net.BCrypt.Verify(password, row.PasswordHash);
    }

    public async Task<string?> GetSignInNameAsync(ulong userId, CancellationToken ct = default)
        => (await FindAsync(userId, ct))?.Username;

    public async Task<SignInNameChangeOutcome> ChangeSignInNameAsync(
        ulong userId,
        string newSignInName,
        ulong actingUserId,
        CancellationToken ct = default)
    {
        var row = await FindAsync(userId, ct);

        if (row is null)
            return SignInNameChangeOutcome.NotFound;

        var newName = newSignInName.Trim();

        if (newName == row.Username)
            return SignInNameChangeOutcome.Unchanged;

        var normalized = SignInNameRules.Normalize(newName);

        if (await _db.Set<AuthUserRow>().AnyAsync(x => x.NormalizedUsername == normalized && x.UserId != row.UserId, ct))
            return SignInNameChangeOutcome.Taken;

        _db.Set<SignInNameChangeRow>().Add(new SignInNameChangeRow
        {
            UserId = row.UserId,
            OldUsername = row.Username,
            NormalizedOldUsername = row.NormalizedUsername,
            NewUsername = newName,
            ChangedByUserId = (long)actingUserId,
            ChangedUtc = DateTime.UtcNow
        });

        row.Username = newName;
        row.NormalizedUsername = normalized;

        // One SaveChanges is one transaction: the name and its history row are written together.
        // The unique index on NormalizedUsername catches a concurrent claim of the same name.
        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            _db.ChangeTracker.Clear();
            return SignInNameChangeOutcome.Taken;
        }

        return SignInNameChangeOutcome.Changed;
    }

    public async Task<IReadOnlyList<SignInNameChange>> GetSignInNameHistoryAsync(ulong userId, CancellationToken ct = default)
    {
        var rows = await _db.Set<SignInNameChangeRow>()
            .AsNoTracking()
            .Where(x => x.UserId == (long)userId)
            .OrderByDescending(x => x.ChangedUtc)
            .ThenByDescending(x => x.Id)
            .ToListAsync(ct);

        return rows
            .Select(x => new SignInNameChange(
                OldSignInName: x.OldUsername,
                NewSignInName: x.NewUsername,
                ChangedByUserId: (ulong)x.ChangedByUserId,
                ChangedAt: new DateTimeOffset(DateTime.SpecifyKind(x.ChangedUtc, DateTimeKind.Utc))))
            .ToList();
    }

    public async Task<bool> WasSignInNameChangedSinceAsync(
        string signInName,
        string password,
        DateTimeOffset since,
        CancellationToken ct = default)
    {
        var normalized = SignInNameRules.Normalize(signInName);
        var sinceUtc = since.UtcDateTime;

        var previousHolderIds = _db.Set<SignInNameChangeRow>()
            .Where(x => x.NormalizedOldUsername == normalized && x.ChangedUtc >= sinceUtc)
            .Select(x => x.UserId);

        var hashes = await _db.Set<AuthUserRow>()
            .AsNoTracking()
            .Where(x => previousHolderIds.Contains(x.UserId))
            .Select(x => x.PasswordHash)
            .ToListAsync(ct);

        return hashes.Any(hash => BCrypt.Net.BCrypt.Verify(password, hash));
    }

    private Task<AuthUserRow?> FindAsync(ulong userId, CancellationToken ct)
        => _db.Set<AuthUserRow>().SingleOrDefaultAsync(x => x.UserId == (long)userId, ct);

    private async Task<string> GenerateUniqueUsernameAsync(string preferredUsername, CancellationToken ct)
    {
        preferredUsername = CredentialGenerator.NormalizeUsername(preferredUsername);

        if (!await IsTakenAsync(preferredUsername, ct))
            return preferredUsername;

        var suffix = 2;

        while (await IsTakenAsync($"{preferredUsername}_{suffix}", ct))
        {
            suffix++;
        }

        return $"{preferredUsername}_{suffix}";
    }

    private Task<bool> IsTakenAsync(string username, CancellationToken ct)
    {
        var normalized = SignInNameRules.Normalize(username);
        return _db.Set<AuthUserRow>().AnyAsync(x => x.NormalizedUsername == normalized, ct);
    }
}
