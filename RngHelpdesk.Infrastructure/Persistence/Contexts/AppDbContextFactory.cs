using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace RngHelpdesk.Infrastructure.Persistence.Contexts;

// Connection string resolution is described in ADR 0009.
internal sealed class AppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    // Not a secret: an identifier naming the user-secrets store, copied from RngHelpdesk.Api's
    // <UserSecretsId> (already committed there) so the Api's user-secrets are visible here.
    private const string ApiUserSecretsId = "10836b0d-182e-4fb4-a219-77c527065498";

    // Never connects: only lets `dotnet ef migrations add` build the context.
    private const string Placeholder = "Host=localhost;Port=5432;Database=rnghelpdesk_placeholder";

    public AppDbContext CreateDbContext(string[] args)
    {
        var configuration = new ConfigurationBuilder()
            .AddUserSecrets(ApiUserSecretsId)
            .AddEnvironmentVariables()
            .Build();

        var connectionString = configuration.GetConnectionString("RngHelpdeskDB") ?? Placeholder;

        var optionsBuilder = new DbContextOptionsBuilder<AppDbContext>();
        optionsBuilder.UseNpgsql(connectionString);

        return new AppDbContext(optionsBuilder.Options);
    }
}
