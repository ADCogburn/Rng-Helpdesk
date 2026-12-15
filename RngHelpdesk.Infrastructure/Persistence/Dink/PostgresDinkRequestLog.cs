using Microsoft.EntityFrameworkCore;
using RngHelpdesk.Contracts.Dink;
using RngHelpdesk.Infrastructure.Persistence.Contexts;

namespace RngHelpdesk.Infrastructure.Persistence.Dink;

public sealed class PostgresDinkRequestLog(AppDbContext db) : IDinkRequestLog
{
    public async Task AppendAsync(DinkRequestLogEntry entry, CancellationToken ct = default)
    {
        db.Set<DinkRequestLogRow>().Add(new DinkRequestLogRow
        {
            ReceivedUtc = entry.ReceivedUtc.UtcDateTime,
            Type = entry.Type,
            Rsn = entry.Rsn,
            AccountHash = entry.AccountHash,
            Accepted = entry.Accepted,
            Outcome = entry.Outcome,
            Reason = entry.Reason,
            DiscordOutcome = entry.DiscordOutcome,
            PayloadJson = entry.PayloadJson
        });

        await db.SaveChangesAsync(ct);
    }

    public async Task<(IReadOnlyList<DinkLogItem> Items, int Total)> QueryAsync(
        DinkLogFilter filter, int page, int pageSize, CancellationToken ct = default)
    {
        var query = db.Set<DinkRequestLogRow>().AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(filter.Outcome))
            query = query.Where(x => x.Outcome == filter.Outcome);

        if (!string.IsNullOrWhiteSpace(filter.Type))
        {
            var type = filter.Type.Trim().ToUpper();
            query = query.Where(x => x.Type == type);
        }

        if (!string.IsNullOrWhiteSpace(filter.Rsn))
        {
            var rsn = filter.Rsn.Trim().ToLower();
            query = query.Where(x => x.Rsn != null && x.Rsn.ToLower() == rsn);
        }

        if (filter.FromUtc is { } from)
            query = query.Where(x => x.ReceivedUtc >= from.UtcDateTime);

        if (filter.ToUtc is { } to)
            query = query.Where(x => x.ReceivedUtc <= to.UtcDateTime);

        var total = await query.CountAsync(ct);

        var rows = await query.OrderByDescending(x => x.ReceivedUtc).ThenByDescending(x => x.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);

        var items = rows.Select(x => new DinkLogItem(
            x.Id, new DateTimeOffset(DateTime.SpecifyKind(x.ReceivedUtc, DateTimeKind.Utc)), x.Type, x.Rsn,
            x.Accepted, x.Outcome, x.Reason, x.DiscordOutcome, x.PayloadJson)).ToList();

        return (items, total);
    }
}
