using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using RngHelpdesk.Infrastructure.Persistence.Contexts;
using RngHelpdesk.Infrastructure.Security;
using Testcontainers.PostgreSql;

namespace RngHelpdesk.Infrastructure.Tests;

/// <summary>
/// The SignInNameChanges migration must carry existing credentials over: it re-keys
/// identity.auth_users by member id and backfills NormalizedUsername before making it unique.
/// Uses its own database, since it starts from the schema before that migration.
/// </summary>
public sealed class SignInNameMigrationTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:16").Build();

    public Task InitializeAsync() => _postgres.StartAsync();

    public Task DisposeAsync() => _postgres.DisposeAsync().AsTask();

    private AppDbContext CreateContext()
        => new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_postgres.GetConnectionString()).Options);

    [Fact]
    public async Task Migrate_ExistingCredentialsStillSignInAndCanChangeTheirName()
    {
        await using (var db = CreateContext())
        {
            await db.GetService<IMigrator>().MigrateAsync("20260729040932_InitAppSchema");

            await using var conn = new NpgsqlConnection(_postgres.GetConnectionString());
            await conn.OpenAsync();
            await using var insert = new NpgsqlCommand(
                """
                INSERT INTO identity.auth_users ("Username", "UserId", "PasswordHash", "MustChangePassword")
                VALUES ('Proto', 1, @a, false), ('wat', 2, @b, true);
                """, conn);
            insert.Parameters.AddWithValue("a", BCrypt.Net.BCrypt.HashPassword("proto-password"));
            insert.Parameters.AddWithValue("b", BCrypt.Net.BCrypt.HashPassword("wat-password"));
            await insert.ExecuteNonQueryAsync();

            await db.Database.MigrateAsync();
        }

        await using (var db = CreateContext())
        {
            var store = new PostgresCredentialStore(db);

            var proto = await store.ValidateCredentialsAsync("proto", "proto-password");
            Assert.Equal(1UL, proto?.UserId);
            Assert.True((await store.ValidateCredentialsAsync("WAT", "wat-password"))?.MustChangePassword);

            Assert.Equal(SignInNameChangeOutcome.Taken, await store.ChangeSignInNameAsync(2, "PROTO", 2));
            Assert.Equal(SignInNameChangeOutcome.Changed, await store.ChangeSignInNameAsync(1, "ProtoHusky", 1));
        }
    }
}
