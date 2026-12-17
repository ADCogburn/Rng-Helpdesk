using Microsoft.EntityFrameworkCore;
using RngHelpdesk.Contracts.Dink;
using RngHelpdesk.Infrastructure.Persistence.Contexts;

namespace RngHelpdesk.Infrastructure.Persistence.Dink;

public sealed class PostgresItemIconStore(AppDbContext db) : IItemIconStore
{
    public Task<bool> ExistsAsync(int itemId, CancellationToken ct = default)
        => db.Set<ItemIconRow>().AnyAsync(x => x.ItemId == itemId, ct);

    public async Task<ItemIcon?> GetAsync(int itemId, CancellationToken ct = default)
    {
        var row = await db.Set<ItemIconRow>().AsNoTracking().SingleOrDefaultAsync(x => x.ItemId == itemId, ct);
        return row is null ? null : new ItemIcon(row.Content, row.ContentType);
    }

    public async Task<IReadOnlySet<int>> GetStoredIdsAsync(IReadOnlyCollection<int> itemIds, CancellationToken ct = default)
        => (await db.Set<ItemIconRow>().AsNoTracking().Where(x => itemIds.Contains(x.ItemId))
            .Select(x => x.ItemId).ToListAsync(ct)).ToHashSet();

    public async Task SaveAsync(int itemId, ItemIcon icon, CancellationToken ct = default)
    {
        // Two drops of one new item can race; the first insert wins.
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO dink.item_icons ("ItemId", "Content", "ContentType", "FetchedUtc")
            VALUES ({itemId}, {icon.Content}, {icon.ContentType}, {DateTime.UtcNow})
            ON CONFLICT ("ItemId") DO NOTHING
            """, ct);
    }
}
