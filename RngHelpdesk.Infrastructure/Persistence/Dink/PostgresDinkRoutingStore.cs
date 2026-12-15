using Microsoft.EntityFrameworkCore;
using RngHelpdesk.Contracts.Dink;
using RngHelpdesk.Infrastructure.Persistence.Contexts;

namespace RngHelpdesk.Infrastructure.Persistence.Dink;

public sealed class PostgresDinkRoutingStore(AppDbContext db) : IDinkRoutingStore
{
    public async Task<IReadOnlyDictionary<string, string>> GetWebhooksAsync(CancellationToken ct = default)
        => await db.Set<DinkTypeWebhookRow>().AsNoTracking().ToDictionaryAsync(x => x.Type, x => x.WebhookUrl, ct);

    public async Task SetWebhookAsync(string type, string webhookUrl, CancellationToken ct = default)
    {
        var row = await db.Set<DinkTypeWebhookRow>().SingleOrDefaultAsync(x => x.Type == type, ct);

        if (row is null)
            db.Set<DinkTypeWebhookRow>().Add(new DinkTypeWebhookRow { Type = type, WebhookUrl = webhookUrl });
        else
            row.WebhookUrl = webhookUrl;

        await db.SaveChangesAsync(ct);
    }
}
