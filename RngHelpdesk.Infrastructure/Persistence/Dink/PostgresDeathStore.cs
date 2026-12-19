using Microsoft.EntityFrameworkCore;
using RngHelpdesk.Contracts.Dink;
using RngHelpdesk.Infrastructure.Persistence.Contexts;

namespace RngHelpdesk.Infrastructure.Persistence.Dink;

/// <summary>Accepted DEATH requests read straight from <c>dink.request_log</c>.</summary>
public sealed class PostgresDinkDeathStore(AppDbContext db) : IDinkDeathStore
{
    public async Task<IReadOnlyList<DeathLogItem>> GetDeathsInRangeAsync(
        DateTimeOffset fromUtc, DateTimeOffset toUtc, CancellationToken ct = default)
    {
        var from = fromUtc.UtcDateTime;
        var to = toUtc.UtcDateTime;

        var rows = await db.Set<DinkRequestLogRow>().AsNoTracking()
            .Where(x => x.Type == "DEATH" && x.Accepted && x.Rsn != null && x.ReceivedUtc >= from && x.ReceivedUtc < to)
            .Select(x => new { x.Id, x.ReceivedUtc, x.Rsn, x.PayloadJson })
            .ToListAsync(ct);

        return rows.Select(x => new DeathLogItem(x.Id, new DateTimeOffset(DateTime.SpecifyKind(x.ReceivedUtc, DateTimeKind.Utc)), x.Rsn!, x.PayloadJson)).ToList();
    }
}

public sealed class PostgresNpcImageStore(AppDbContext db) : INpcImageStore
{
    public async Task<NpcImage?> GetAsync(string key, CancellationToken ct = default)
    {
        var row = await db.Set<NpcImageRow>().AsNoTracking().SingleOrDefaultAsync(x => x.Key == key, ct);
        return row is null ? null : new NpcImage(row.Content, row.ContentType);
    }

    public async Task<IReadOnlySet<string>> GetStoredKeysAsync(IReadOnlyCollection<string> keys, CancellationToken ct = default)
        => (await db.Set<NpcImageRow>().AsNoTracking().Where(x => keys.Contains(x.Key)).Select(x => x.Key).ToListAsync(ct)).ToHashSet();

    public async Task SaveAsync(string key, NpcImage image, CancellationToken ct = default)
    {
        // Two requests can race to store the same new image; the first insert wins.
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO dink.npc_images ("Key", "Content", "ContentType", "FetchedUtc")
            VALUES ({key}, {image.Content}, {image.ContentType}, {DateTime.UtcNow})
            ON CONFLICT ("Key") DO NOTHING
            """, ct);
    }
}
