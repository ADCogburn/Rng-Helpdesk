using Microsoft.EntityFrameworkCore;
using RngHelpdesk.Contracts.Newsletters;
using RngHelpdesk.Infrastructure.Persistence.Contexts;

namespace RngHelpdesk.Infrastructure.Persistence.Newsletters;

public sealed class PostgresNewsletterStore(AppDbContext db) : INewsletterStore
{
    private static DateTimeOffset Utc(DateTime d) => new(DateTime.SpecifyKind(d, DateTimeKind.Utc));

    private static Newsletter ToModel(NewsletterRow r) => new(
        r.Month, r.Title, r.Body, Enum.Parse<NewsletterStatus>(r.Status), Utc(r.CreatedUtc),
        r.EditedUtc is { } e ? Utc(e) : null, r.PostedUtc is { } p ? Utc(p) : null,
        r.PostedBy is { } by ? (ulong)by : null, r.DiscordMessageId);

    public async Task<Newsletter?> GetAsync(DateOnly month, CancellationToken ct = default) =>
        await db.Set<NewsletterRow>().AsNoTracking().FirstOrDefaultAsync(x => x.Month == month, ct) is { } row ? ToModel(row) : null;

    public async Task<IReadOnlyList<Newsletter>> ListAsync(CancellationToken ct = default) =>
        (await db.Set<NewsletterRow>().AsNoTracking().OrderByDescending(x => x.Month).ToListAsync(ct)).Select(ToModel).ToList();

    public async Task<bool> TryCreateAsync(DateOnly month, string title, string body, DateTimeOffset now, CancellationToken ct = default)
    {
        // The primary key (month) makes the insert the guard: a second one inserts nothing.
        var rows = await db.Database.ExecuteSqlInterpolatedAsync(
            $"""INSERT INTO discord.newsletters ("Month", "Title", "Body", "Status", "CreatedUtc") VALUES ({month}, {title}, {body}, {nameof(NewsletterStatus.Draft)}, {now.UtcDateTime}) ON CONFLICT DO NOTHING""",
            ct);
        return rows == 1;
    }

    public async Task<bool> UpdateDraftAsync(DateOnly month, string title, string body, DateTimeOffset now, CancellationToken ct = default) =>
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""UPDATE discord.newsletters SET "Title" = {title}, "Body" = {body}, "EditedUtc" = {now.UtcDateTime} WHERE "Month" = {month} AND "Status" = {nameof(NewsletterStatus.Draft)}""",
            ct) == 1;

    public async Task<bool> MarkPostedAsync(DateOnly month, ulong postedBy, string discordMessageId, DateTimeOffset now, CancellationToken ct = default) =>
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""UPDATE discord.newsletters SET "Status" = {nameof(NewsletterStatus.Posted)}, "PostedUtc" = {now.UtcDateTime}, "PostedBy" = {(long)postedBy}, "DiscordMessageId" = {discordMessageId} WHERE "Month" = {month} AND "Status" = {nameof(NewsletterStatus.Draft)}""",
            ct) == 1;
}
