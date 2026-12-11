using RngHelpdesk.Infrastructure.Security;

namespace RngHelpdesk.Infrastructure.Tests;

public sealed class PostgresCredentialStoreTests : IClassFixture<MigrationFixture>
{
    private readonly MigrationFixture _fixture;

    public PostgresCredentialStoreTests(MigrationFixture fixture)
    {
        _fixture = fixture;
    }

    private static ulong NewUserId() => (ulong)Random.Shared.NextInt64(1, long.MaxValue);

    [Fact]
    public async Task ResetPassword_ReplacesPasswordAndRequiresAChange_KeepingTheSignInName()
    {
        var userId = NewUserId();
        var username = $"reset{userId}";

        await using (var db = _fixture.CreateContext())
        {
            await new PostgresCredentialStore(db).SeedCredentialsAsync(userId, username, "old-password");
        }

        string? temporaryPassword;
        await using (var db = _fixture.CreateContext())
        {
            temporaryPassword = await new PostgresCredentialStore(db).ResetPasswordAsync(userId);
        }

        Assert.False(string.IsNullOrEmpty(temporaryPassword));

        await using (var db = _fixture.CreateContext())
        {
            var store = new PostgresCredentialStore(db);

            Assert.Null(await store.ValidateCredentialsAsync(username, "old-password"));
            var authenticated = await store.ValidateCredentialsAsync(username, temporaryPassword!);
            Assert.NotNull(authenticated);
            Assert.True(authenticated!.MustChangePassword);
        }
    }

    [Fact]
    public async Task ResetPassword_UnknownMember_ReturnsNull()
    {
        await using var db = _fixture.CreateContext();

        Assert.Null(await new PostgresCredentialStore(db).ResetPasswordAsync(NewUserId()));
    }

    [Fact]
    public async Task CreateValidateChangePassword_RoundTripsThroughARealPostgresInstance()
    {
        var userId = NewUserId();
        string username;
        string temporaryPassword;

        await using (var db = _fixture.CreateContext())
        {
            (username, temporaryPassword) = await new PostgresCredentialStore(db)
                .CreateTemporaryCredentialsAsync(userId, "RoundTripUser");
        }

        // Each step below re-opens a fresh AppDbContext (a fresh Postgres connection), proving
        // state actually persisted rather than just living in one EF change tracker's cache.
        await using (var db = _fixture.CreateContext())
        {
            var authenticated = await new PostgresCredentialStore(db)
                .ValidateCredentialsAsync(username, temporaryPassword);

            Assert.NotNull(authenticated);
            Assert.Equal(userId, authenticated!.UserId);
            Assert.Equal(username, authenticated.Username);
            Assert.True(authenticated.MustChangePassword);
        }

        await using (var db = _fixture.CreateContext())
        {
            await new PostgresCredentialStore(db).ChangePasswordAsync(userId, "a-new-password");
        }

        await using (var db = _fixture.CreateContext())
        {
            var store = new PostgresCredentialStore(db);

            Assert.Null(await store.ValidateCredentialsAsync(username, temporaryPassword));

            var afterChange = await store.ValidateCredentialsAsync(username, "a-new-password");
            Assert.NotNull(afterChange);
            Assert.Equal(userId, afterChange!.UserId);
            Assert.False(afterChange.MustChangePassword);
        }
    }

    [Fact]
    public async Task SeedCredentialsAsync_PersistsCredentialsWithoutMustChangePassword()
    {
        await using var db = _fixture.CreateContext();
        var store = new PostgresCredentialStore(db);
        var userId = NewUserId();

        await store.SeedCredentialsAsync(userId, $"seeded-{userId}", "seed-password");

        var authenticated = await store.ValidateCredentialsAsync($"seeded-{userId}", "seed-password");
        Assert.NotNull(authenticated);
        Assert.Equal(userId, authenticated!.UserId);
        Assert.False(authenticated.MustChangePassword);
    }

    [Fact]
    public async Task SeedCredentialsAsync_MustChangePasswordRequested_PersistsTheFlag()
    {
        await using var db = _fixture.CreateContext();
        var store = new PostgresCredentialStore(db);
        var userId = NewUserId();

        await store.SeedCredentialsAsync(userId, $"bootstrap-{userId}", "seed-password", mustChangePassword: true);

        var authenticated = await store.ValidateCredentialsAsync($"bootstrap-{userId}", "seed-password");
        Assert.NotNull(authenticated);
        Assert.True(authenticated!.MustChangePassword);
    }

    [Fact]
    public async Task SeedCredentialsAsync_CalledAgainForSameUser_OverwritesThePriorCredential()
    {
        await using var db = _fixture.CreateContext();
        var store = new PostgresCredentialStore(db);
        var userId = NewUserId();

        await store.SeedCredentialsAsync(userId, $"seeded-{userId}", "first-password");
        await store.SeedCredentialsAsync(userId, $"seeded-{userId}", "second-password");

        Assert.Null(await store.ValidateCredentialsAsync($"seeded-{userId}", "first-password"));
        Assert.NotNull(await store.ValidateCredentialsAsync($"seeded-{userId}", "second-password"));
    }

    [Fact]
    public async Task ValidateCredentialsAsync_WrongPassword_ReturnsNull()
    {
        await using var db = _fixture.CreateContext();
        var store = new PostgresCredentialStore(db);
        var userId = NewUserId();

        await store.SeedCredentialsAsync(userId, $"wrongpw-{userId}", "correct-password");

        Assert.Null(await store.ValidateCredentialsAsync($"wrongpw-{userId}", "incorrect-password"));
    }

    [Fact]
    public async Task ValidateCredentialsAsync_UnknownUsername_ReturnsNull()
    {
        await using var db = _fixture.CreateContext();
        var store = new PostgresCredentialStore(db);

        Assert.Null(await store.ValidateCredentialsAsync("no-such-user", "whatever"));
    }

    [Fact]
    public async Task CreateTemporaryCredentialsAsync_PreferredUsernameAlreadyTaken_GeneratesASuffixedUsername()
    {
        await using var db = _fixture.CreateContext();
        var store = new PostgresCredentialStore(db);

        var (firstUsername, _) = await store.CreateTemporaryCredentialsAsync(NewUserId(), "duplicate-name");
        var (secondUsername, _) = await store.CreateTemporaryCredentialsAsync(NewUserId(), "duplicate-name");

        Assert.Equal("duplicate-name", firstUsername);
        Assert.Equal("duplicate-name_2", secondUsername);
    }

    [Fact]
    public async Task ChangePasswordAsync_UnknownUser_Throws()
    {
        await using var db = _fixture.CreateContext();
        var store = new PostgresCredentialStore(db);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => store.ChangePasswordAsync(NewUserId(), "new-password"));
    }

    // -- Sign-in name --

    [Fact]
    public async Task ValidateCredentialsAsync_MatchesTheSignInNameIgnoringCase()
    {
        var userId = NewUserId();
        await using (var db = _fixture.CreateContext())
            await new PostgresCredentialStore(db).SeedCredentialsAsync(userId, $"MixedCase-{userId}", "pw-123456");

        await using (var db = _fixture.CreateContext())
            Assert.NotNull(await new PostgresCredentialStore(db).ValidateCredentialsAsync($"mixedcase-{userId}".ToUpperInvariant(), "pw-123456"));
    }

    [Fact]
    public async Task ChangeSignInNameAsync_PersistsTheNameAndOneHistoryRowAndKeepsThePassword()
    {
        var userId = NewUserId();
        var actingUserId = NewUserId();
        await using (var db = _fixture.CreateContext())
            await new PostgresCredentialStore(db).SeedCredentialsAsync(userId, $"before-{userId}", "pw-123456");

        await using (var db = _fixture.CreateContext())
        {
            var outcome = await new PostgresCredentialStore(db).ChangeSignInNameAsync(userId, $"  After {userId} ", actingUserId);
            Assert.Equal(SignInNameChangeOutcome.Changed, outcome);
        }

        await using (var db = _fixture.CreateContext())
        {
            var store = new PostgresCredentialStore(db);
            Assert.Equal($"After {userId}", await store.GetSignInNameAsync(userId));
            Assert.NotNull(await store.ValidateCredentialsAsync($"after {userId}", "pw-123456"));
            Assert.Null(await store.ValidateCredentialsAsync($"before-{userId}", "pw-123456"));

            var change = Assert.Single(await store.GetSignInNameHistoryAsync(userId));
            Assert.Equal($"before-{userId}", change.OldSignInName);
            Assert.Equal($"After {userId}", change.NewSignInName);
            Assert.Equal(actingUserId, change.ChangedByUserId);
            Assert.True(DateTimeOffset.UtcNow - change.ChangedAt < TimeSpan.FromMinutes(1));
        }
    }

    [Fact]
    public async Task ChangeSignInNameAsync_NameHeldByAnotherMemberInAnyCase_ReturnsTakenAndChangesNothing()
    {
        var holder = NewUserId();
        var userId = NewUserId();
        await using (var db = _fixture.CreateContext())
        {
            var store = new PostgresCredentialStore(db);
            await store.SeedCredentialsAsync(holder, $"Held-{holder}", "pw-123456");
            await store.SeedCredentialsAsync(userId, $"mine-{userId}", "pw-123456");
        }

        await using (var db = _fixture.CreateContext())
        {
            var store = new PostgresCredentialStore(db);
            Assert.Equal(SignInNameChangeOutcome.Taken, await store.ChangeSignInNameAsync(userId, $"HELD-{holder}", userId));
            Assert.Equal($"mine-{userId}", await store.GetSignInNameAsync(userId));
            Assert.Empty(await store.GetSignInNameHistoryAsync(userId));
        }
    }

    [Fact]
    public async Task ChangeSignInNameAsync_SameName_ReturnsUnchangedAndRecordsNothing()
    {
        var userId = NewUserId();
        await using var db = _fixture.CreateContext();
        var store = new PostgresCredentialStore(db);
        await store.SeedCredentialsAsync(userId, $"same-{userId}", "pw-123456");

        Assert.Equal(SignInNameChangeOutcome.Unchanged, await store.ChangeSignInNameAsync(userId, $"same-{userId}", userId));
        Assert.Empty(await store.GetSignInNameHistoryAsync(userId));
    }

    [Fact]
    public async Task ChangeSignInNameAsync_UnknownMember_ReturnsNotFound()
    {
        await using var db = _fixture.CreateContext();

        Assert.Equal(SignInNameChangeOutcome.NotFound, await new PostgresCredentialStore(db).ChangeSignInNameAsync(NewUserId(), "anything", 1));
    }

    [Fact]
    public async Task WasSignInNameChangedSinceAsync_OnlyForThePreviousHoldersPasswordWithinTheWindow()
    {
        var userId = NewUserId();
        await using (var db = _fixture.CreateContext())
        {
            var store = new PostgresCredentialStore(db);
            await store.SeedCredentialsAsync(userId, $"old-{userId}", "pw-123456");
            await store.ChangeSignInNameAsync(userId, $"new-{userId}", userId);
        }

        await using (var db = _fixture.CreateContext())
        {
            var store = new PostgresCredentialStore(db);
            var since = DateTimeOffset.UtcNow.AddDays(-30);

            Assert.True(await store.WasSignInNameChangedSinceAsync($"OLD-{userId}", "pw-123456", since));
            Assert.False(await store.WasSignInNameChangedSinceAsync($"old-{userId}", "wrong-password", since));
            Assert.False(await store.WasSignInNameChangedSinceAsync($"new-{userId}", "pw-123456", since));
            Assert.False(await store.WasSignInNameChangedSinceAsync($"old-{userId}", "pw-123456", DateTimeOffset.UtcNow.AddMinutes(1)));
        }
    }
}

