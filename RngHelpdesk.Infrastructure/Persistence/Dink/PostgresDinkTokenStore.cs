using Microsoft.EntityFrameworkCore;
using RngHelpdesk.Contracts.Dink;
using RngHelpdesk.Infrastructure.Persistence.Contexts;

namespace RngHelpdesk.Infrastructure.Persistence.Dink;

public sealed class PostgresDinkTokenStore(AppDbContext db) : IDinkTokenStore
{
    public async Task<string?> GetHashAsync(CancellationToken ct = default)
        => await db.Set<DinkTokenRow>()
            .Where(x => x.Id == DinkTokenRow.SingletonId)
            .Select(x => x.TokenHash)
            .SingleOrDefaultAsync(ct);

    public async Task SetHashAsync(string hash, ulong rotatedBy, CancellationToken ct = default)
    {
        var row = await db.Set<DinkTokenRow>().SingleOrDefaultAsync(x => x.Id == DinkTokenRow.SingletonId, ct);

        if (row is null)
        {
            row = new DinkTokenRow();
            db.Set<DinkTokenRow>().Add(row);
        }

        row.TokenHash = hash;
        row.RotatedUtc = DateTime.UtcNow;
        row.RotatedBy = unchecked((long)rotatedBy);

        await db.SaveChangesAsync(ct);
    }

    public async Task<DateTimeOffset?> GetRotatedUtcAsync(CancellationToken ct = default)
    {
        var rotated = await db.Set<DinkTokenRow>().AsNoTracking()
            .Where(x => x.Id == DinkTokenRow.SingletonId)
            .Select(x => (DateTime?)x.RotatedUtc)
            .SingleOrDefaultAsync(ct);

        return rotated is { } value ? new DateTimeOffset(DateTime.SpecifyKind(value, DateTimeKind.Utc)) : null;
    }
}
