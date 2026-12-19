using Microsoft.EntityFrameworkCore;
using RngHelpdesk.Contracts.Events;
using RngHelpdesk.Infrastructure.Persistence.Contexts;

namespace RngHelpdesk.Infrastructure.Persistence.Events;

public sealed class PostgresWomCompetitionStore(AppDbContext db) : IWomCompetitionStore
{
    public async Task<IReadOnlyList<WomLink>> ListAsync(long eventId, CancellationToken ct = default)
    {
        var rows = await db.Set<WomCompetitionRow>().AsNoTracking().Where(x => x.EventId == eventId).OrderBy(x => x.Metric).ToListAsync(ct);
        return rows.Select(ToLink).ToList();
    }

    public async Task<IReadOnlyList<long>> ListEventIdsWithActiveLinksAsync(CancellationToken ct = default) =>
        await db.Set<WomCompetitionRow>().AsNoTracking().Where(x => x.DeletedUtc == null).Select(x => x.EventId).Distinct().ToListAsync(ct);

    public async Task SaveAsync(WomLink link, CancellationToken ct = default)
    {
        var row = await db.Set<WomCompetitionRow>().FirstOrDefaultAsync(x => x.EventId == link.EventId && x.Metric == link.Metric, ct);

        if (row is null)
        {
            row = new WomCompetitionRow { EventId = link.EventId, Metric = link.Metric };
            db.Set<WomCompetitionRow>().Add(row);
        }

        row.WomId = link.WomId;
        row.VerificationCode = link.VerificationCode;
        row.SyncedHash = link.SyncedHash;
        row.LastError = link.LastError;
        row.LastAttemptUtc = link.LastAttemptUtc?.UtcDateTime;
        row.DeletedUtc = link.DeletedUtc?.UtcDateTime;
        await db.SaveChangesAsync(ct);
        db.Entry(row).State = EntityState.Detached;
    }

    private static WomLink ToLink(WomCompetitionRow r) => new(r.EventId, r.Metric, r.WomId, r.VerificationCode, r.SyncedHash, r.LastError,
        r.LastAttemptUtc is null ? null : new DateTimeOffset(DateTime.SpecifyKind(r.LastAttemptUtc.Value, DateTimeKind.Utc)),
        r.DeletedUtc is null ? null : new DateTimeOffset(DateTime.SpecifyKind(r.DeletedUtc.Value, DateTimeKind.Utc)));
}
