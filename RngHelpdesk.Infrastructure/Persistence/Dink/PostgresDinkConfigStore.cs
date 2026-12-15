using Microsoft.EntityFrameworkCore;
using RngHelpdesk.Contracts.Dink;
using RngHelpdesk.Infrastructure.Persistence.Contexts;

namespace RngHelpdesk.Infrastructure.Persistence.Dink;

public sealed class PostgresDinkConfigStore(AppDbContext db) : IDinkConfigStore
{
    public async Task<string?> GetAsync(CancellationToken ct = default)
        => await db.Set<DinkConfigRow>()
            .Where(x => x.Id == DinkConfigRow.SingletonId)
            .Select(x => x.Json)
            .SingleOrDefaultAsync(ct);

    public async Task SaveAsync(string json, ulong savedBy, CancellationToken ct = default)
    {
        var row = await db.Set<DinkConfigRow>().SingleOrDefaultAsync(x => x.Id == DinkConfigRow.SingletonId, ct);

        if (row is null)
        {
            row = new DinkConfigRow();
            db.Set<DinkConfigRow>().Add(row);
        }

        row.Json = json;
        row.UpdatedUtc = DateTime.UtcNow;
        row.UpdatedBy = unchecked((long)savedBy);

        await db.SaveChangesAsync(ct);
    }
}
