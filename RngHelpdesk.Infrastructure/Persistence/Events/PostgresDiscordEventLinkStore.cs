using Microsoft.EntityFrameworkCore;
using RngHelpdesk.Contracts.Events;
using RngHelpdesk.Infrastructure.Persistence.Contexts;

namespace RngHelpdesk.Infrastructure.Persistence.Events;

public sealed class PostgresDiscordEventLinkStore(AppDbContext db) : IDiscordEventLinkStore
{
    public async Task<DiscordEventLink?> GetAsync(long eventId, CancellationToken ct = default)
    {
        var row = await db.Set<DiscordEventRow>().AsNoTracking().FirstOrDefaultAsync(x => x.EventId == eventId, ct);
        return row is null ? null : ToLink(row);
    }

    public async Task<IReadOnlyList<long>> ListUnfinishedEventIdsAsync(CancellationToken ct = default) =>
        await db.Set<DiscordEventRow>().AsNoTracking()
            .Where(x => x.DeletedUtc == null && x.ResultsPostedUtc == null).Select(x => x.EventId).ToListAsync(ct);

    public async Task SaveAsync(DiscordEventLink link, CancellationToken ct = default)
    {
        var row = await db.Set<DiscordEventRow>().FirstOrDefaultAsync(x => x.EventId == link.EventId, ct);

        if (row is null)
        {
            row = new DiscordEventRow { EventId = link.EventId };
            db.Set<DiscordEventRow>().Add(row);
        }

        row.ScheduledEventId = link.ScheduledEventId;
        row.SyncedHash = link.SyncedHash;
        row.StartPostedUtc = link.StartPostedUtc?.UtcDateTime;
        row.ResultsPostedUtc = link.ResultsPostedUtc?.UtcDateTime;
        row.LastError = link.LastError;
        row.LastAttemptUtc = link.LastAttemptUtc?.UtcDateTime;
        row.DeletedUtc = link.DeletedUtc?.UtcDateTime;
        await db.SaveChangesAsync(ct);
        db.Entry(row).State = EntityState.Detached;
    }

    private static DateTimeOffset? Utc(DateTime? d) => d is null ? null : new DateTimeOffset(DateTime.SpecifyKind(d.Value, DateTimeKind.Utc));

    private static DiscordEventLink ToLink(DiscordEventRow r) => new(r.EventId, r.ScheduledEventId, r.SyncedHash,
        Utc(r.StartPostedUtc), Utc(r.ResultsPostedUtc), r.LastError, Utc(r.LastAttemptUtc), Utc(r.DeletedUtc));
}
