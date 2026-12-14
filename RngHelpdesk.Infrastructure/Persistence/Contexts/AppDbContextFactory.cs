using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace RngHelpdesk.Infrastructure.Persistence.Contexts;

internal sealed class AppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        // Inert placeholder: scaffolding migrations never connects. See ADR 0009.
        var optionsBuilder = new DbContextOptionsBuilder<AppDbContext>();
        optionsBuilder.UseNpgsql("Host=localhost;Port=5432;Database=rnghelpdesk_design");

        return new AppDbContext(optionsBuilder.Options);
    }
}
