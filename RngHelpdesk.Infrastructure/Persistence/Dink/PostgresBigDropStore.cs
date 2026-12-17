using Microsoft.EntityFrameworkCore;
using RngHelpdesk.Contracts.Dink;
using RngHelpdesk.Infrastructure.Persistence.Contexts;

namespace RngHelpdesk.Infrastructure.Persistence.Dink;

public sealed class PostgresBigDropStore(AppDbContext db) : IBigDropStore
{
    public async Task AddAsync(IReadOnlyList<NewBigDrop> drops, CancellationToken ct = default)
    {
        db.Set<BigDropRow>().AddRange(drops.Select(d => new BigDropRow
        {
            RecordedUtc = d.RecordedUtc.UtcDateTime,
            Rsn = d.Rsn,
            ItemId = d.ItemId,
            ItemName = d.ItemName,
            Quantity = d.Quantity,
            PriceEach = d.PriceEach,
            Source = d.Source
        }));

        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<BigDropItem>> GetLatestAsync(int count, CancellationToken ct = default)
    {
        var rows = await db.Set<BigDropRow>().AsNoTracking()
            .OrderByDescending(x => x.RecordedUtc).ThenByDescending(x => x.Id)
            .Take(count).ToListAsync(ct);

        return rows.Select(x => new BigDropItem(
            x.Id, new DateTimeOffset(DateTime.SpecifyKind(x.RecordedUtc, DateTimeKind.Utc)),
            x.Rsn, x.ItemId, x.ItemName, x.Quantity, x.PriceEach, x.Source)).ToList();
    }
}
