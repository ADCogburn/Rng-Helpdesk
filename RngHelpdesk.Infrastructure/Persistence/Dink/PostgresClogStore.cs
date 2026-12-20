using Microsoft.EntityFrameworkCore;
using RngHelpdesk.Contracts.Dink;
using RngHelpdesk.Infrastructure.Persistence.Contexts;

namespace RngHelpdesk.Infrastructure.Persistence.Dink;

/// <summary>Accepted COLLECTION requests read straight from <c>dink.request_log</c>.</summary>
public sealed class PostgresDinkClogStore(AppDbContext db) : IDinkClogStore
{
    public async Task<IReadOnlyList<ClogLogItem>> GetCollectionsInRangeAsync(
        DateTimeOffset fromUtc, DateTimeOffset toUtc, CancellationToken ct = default)
    {
        var from = fromUtc.UtcDateTime;
        var to = toUtc.UtcDateTime;

        var rows = await db.Set<DinkRequestLogRow>().AsNoTracking()
            .Where(x => x.Type == "COLLECTION" && x.Accepted && x.Rsn != null && x.ReceivedUtc >= from && x.ReceivedUtc < to)
            .Select(x => new { x.Id, x.ReceivedUtc, x.Rsn, x.PayloadJson })
            .ToListAsync(ct);

        return rows.Select(x => new ClogLogItem(x.Id, new DateTimeOffset(DateTime.SpecifyKind(x.ReceivedUtc, DateTimeKind.Utc)), x.Rsn!, x.PayloadJson)).ToList();
    }
}

public sealed class PostgresClogRarityStore(AppDbContext db) : IClogRarityStore
{
    public async Task<IReadOnlyList<ClogRarity>> GetAllAsync(CancellationToken ct = default)
        => await db.Set<ClogRarityRow>().AsNoTracking()
            .Select(x => new ClogRarity(x.ItemId, x.Name, x.Tab, x.CompletionPercent))
            .ToListAsync(ct);

    public async Task<DateTimeOffset?> GetFetchedUtcAsync(CancellationToken ct = default)
    {
        return await db.Set<ClogRarityRow>().AsNoTracking().MaxAsync(x => (DateTimeOffset?)x.FetchedUtc, ct);
    }

    public async Task ReplaceAllAsync(IReadOnlyList<ClogRarity> items, DateTimeOffset fetchedUtc, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlRawAsync("DELETE FROM dink.clog_rarity", ct);
        db.Set<ClogRarityRow>().AddRange(items.Select(x => new ClogRarityRow
        {
            ItemId = x.ItemId, Name = x.Name, Tab = x.Tab, CompletionPercent = x.CompletionPercent, FetchedUtc = fetchedUtc.ToUniversalTime()
        }));
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }
}
