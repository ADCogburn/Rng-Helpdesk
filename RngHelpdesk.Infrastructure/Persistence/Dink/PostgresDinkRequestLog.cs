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
            Reason = entry.Reason,
            DiscordOutcome = entry.DiscordOutcome,
            PayloadJson = entry.PayloadJson
        });

        await db.SaveChangesAsync(ct);
    }
}
