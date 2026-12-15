using Microsoft.EntityFrameworkCore;
using RngHelpdesk.Contracts.Dink;
using RngHelpdesk.Infrastructure.Persistence.Contexts;

namespace RngHelpdesk.Infrastructure.Persistence.Dink;

public sealed class PostgresDinkAccountBindingStore(AppDbContext db) : IDinkAccountBindingStore
{
    public async Task<string> BindIfUnseenAsync(string rsn, string accountHash, CancellationToken ct = default)
    {
        var key = rsn.ToLowerInvariant();

        // Atomic: two first requests for one RSN race on the primary key, and only one insert wins.
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO dink.account_bindings ("Rsn", "AccountHash", "BoundUtc")
            VALUES ({key}, {accountHash}, {DateTime.UtcNow})
            ON CONFLICT ("Rsn") DO NOTHING
            """, ct);

        return await db.Set<DinkAccountBindingRow>().AsNoTracking()
            .Where(x => x.Rsn == key)
            .Select(x => x.AccountHash)
            .SingleAsync(ct);
    }
}
