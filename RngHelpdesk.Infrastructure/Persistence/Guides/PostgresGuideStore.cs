using Microsoft.EntityFrameworkCore;
using Npgsql;
using RngHelpdesk.Contracts.Guides;
using RngHelpdesk.Infrastructure.Persistence.Contexts;

namespace RngHelpdesk.Infrastructure.Persistence.Guides;

public sealed class PostgresGuideStore(AppDbContext db) : IGuideStore
{
    private static DateTimeOffset Utc(DateTime d) => new(DateTime.SpecifyKind(d, DateTimeKind.Utc));

    private static string Normalize(string name) => name.Trim().ToLowerInvariant();

    private static bool IsUniqueViolation(DbUpdateException e) => e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };

    private static GuidePage ToPage(GuidePageRow r) => new(
        r.Id, r.Name, Enum.Parse<PageKind>(r.Kind), r.SectionId, r.Locked, r.Archived, r.CurrentVersion, Utc(r.CreatedUtc));

    private static GuideVersion ToVersion(GuideVersionRow r) => new(r.PageId, r.Version, r.Body, (ulong)r.MemberId, r.Summary, Utc(r.CreatedUtc));

    public async Task<IReadOnlyList<GuideSection>> ListSectionsAsync(CancellationToken ct = default) =>
        (await db.Set<GuideSectionRow>().AsNoTracking().OrderBy(x => x.SortOrder).ThenBy(x => x.Id).ToListAsync(ct))
        .Select(r => new GuideSection(r.Id, r.Name, r.SortOrder)).ToList();

    public async Task<GuideSection?> CreateSectionAsync(string name, CancellationToken ct = default)
    {
        var next = await db.Set<GuideSectionRow>().MaxAsync(x => (int?)x.SortOrder, ct) is { } max ? max + 1 : 0;
        var row = new GuideSectionRow { Name = name, NormalizedName = Normalize(name), SortOrder = next };
        db.Add(row);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException e) when (IsUniqueViolation(e))
        {
            db.Entry(row).State = EntityState.Detached;
            return null;
        }

        return new GuideSection(row.Id, row.Name, row.SortOrder);
    }

    public async Task<bool> RenameSectionAsync(int id, string name, CancellationToken ct = default)
    {
        var row = await db.Set<GuideSectionRow>().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (row is null)
            return false;

        row.Name = name;
        row.NormalizedName = Normalize(name);
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException e) when (IsUniqueViolation(e))
        {
            db.Entry(row).State = EntityState.Detached;
            return false;
        }
    }

    public async Task ReorderSectionsAsync(IReadOnlyList<int> orderedIds, CancellationToken ct = default)
    {
        var rows = await db.Set<GuideSectionRow>().ToListAsync(ct);
        for (var i = 0; i < orderedIds.Count; i++)
            rows.First(r => r.Id == orderedIds[i]).SortOrder = i;

        await db.SaveChangesAsync(ct);
    }

    public async Task<bool> DeleteSectionIfEmptyAsync(int id, CancellationToken ct = default) =>
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""DELETE FROM guides.sections s WHERE s."Id" = {id} AND NOT EXISTS (SELECT 1 FROM guides.pages p WHERE p."SectionId" = s."Id")""", ct) == 1;

    public async Task<GuidePage?> GetPageAsync(long id, CancellationToken ct = default) =>
        await db.Set<GuidePageRow>().AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct) is { } r ? ToPage(r) : null;

    public async Task<IReadOnlyList<GuidePage>> ListPagesAsync(CancellationToken ct = default) =>
        (await db.Set<GuidePageRow>().AsNoTracking().ToListAsync(ct)).Select(ToPage).ToList();

    public async Task<GuidePage?> CreatePageAsync(
        string name, PageKind kind, int? sectionId, string body, ulong memberId, string? summary, DateTimeOffset now, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var row = new GuidePageRow
        {
            Name = name, NormalizedName = Normalize(name), Kind = kind.ToString(), SectionId = sectionId, CurrentVersion = 1, CreatedUtc = now.UtcDateTime
        };
        db.Add(row);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException e) when (IsUniqueViolation(e))
        {
            db.Entry(row).State = EntityState.Detached;
            return null;
        }

        db.Add(new GuideVersionRow { PageId = row.Id, Version = 1, Body = body, MemberId = (long)memberId, Summary = summary, CreatedUtc = now.UtcDateTime });
        foreach (var target in GuideLinks.Extract(body))
            db.Add(new GuideLinkRow { PageId = row.Id, TargetName = target });

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ToPage(row);
    }

    public async Task<int?> TryAddVersionAsync(
        long pageId, int baseVersion, string body, int? sectionId, ulong memberId, string? summary, DateTimeOffset now, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var next = baseVersion + 1;

        // The conditional update is the guard: only a save that started from the current version moves it on.
        var moved = await db.Database.ExecuteSqlInterpolatedAsync(
            $"""UPDATE guides.pages SET "CurrentVersion" = {next}, "SectionId" = {sectionId} WHERE "Id" = {pageId} AND "CurrentVersion" = {baseVersion}""", ct);
        if (moved != 1)
            return null;

        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""INSERT INTO guides.page_versions ("PageId", "Version", "Body", "MemberId", "Summary", "CreatedUtc") VALUES ({pageId}, {next}, {body}, {(long)memberId}, {summary}, {now.UtcDateTime})""", ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"""DELETE FROM guides.page_links WHERE "PageId" = {pageId}""", ct);
        foreach (var target in GuideLinks.Extract(body))
            await db.Database.ExecuteSqlInterpolatedAsync($"""INSERT INTO guides.page_links ("PageId", "TargetName") VALUES ({pageId}, {target})""", ct);

        await tx.CommitAsync(ct);
        return next;
    }

    public async Task<GuideVersion?> GetVersionAsync(long pageId, int version, CancellationToken ct = default) =>
        await db.Set<GuideVersionRow>().AsNoTracking().FirstOrDefaultAsync(x => x.PageId == pageId && x.Version == version, ct) is { } r ? ToVersion(r) : null;

    public async Task<IReadOnlyList<GuideVersion>> ListVersionsAsync(long pageId, CancellationToken ct = default) =>
        (await db.Set<GuideVersionRow>().AsNoTracking().Where(x => x.PageId == pageId).OrderByDescending(x => x.Version).ToListAsync(ct))
        .Select(ToVersion).ToList();

    public async Task SetLockedAsync(long pageId, bool locked, CancellationToken ct = default) =>
        await db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE guides.pages SET "Locked" = {locked} WHERE "Id" = {pageId}""", ct);

    public async Task SetArchivedAsync(long pageId, bool archived, CancellationToken ct = default) =>
        await db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE guides.pages SET "Archived" = {archived} WHERE "Id" = {pageId}""", ct);

    public async Task<IReadOnlyList<GuidePage>> FindLinkingAsync(long pageId, CancellationToken ct = default)
    {
        var marker = $"%](/guides/{pageId})%";
        var rows = await db.Set<GuidePageRow>().FromSqlInterpolated(
            $"""
             SELECT p.* FROM guides.pages p
             JOIN guides.page_versions v ON v."PageId" = p."Id" AND v."Version" = p."CurrentVersion"
             WHERE NOT p."Archived" AND p."Id" <> {pageId}
               AND (v."Body" LIKE {marker}
                    OR EXISTS (SELECT 1 FROM guides.page_links l
                               JOIN guides.pages t ON t."NormalizedName" = l."TargetName"
                               WHERE l."PageId" = p."Id" AND t."Id" = {pageId}))
             """).AsNoTracking().OrderBy(x => x.Name).ToListAsync(ct);
        return rows.Select(ToPage).ToList();
    }

    public async Task<int?> GetMinimumRankIdAsync(CancellationToken ct = default) =>
        (await db.Set<GuideSettingsRow>().AsNoTracking().FirstOrDefaultAsync(x => x.Id == 1, ct))?.MinimumRankId;

    public async Task SetMinimumRankIdAsync(int rankId, ulong setBy, DateTimeOffset now, CancellationToken ct = default) =>
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
             INSERT INTO guides.settings ("Id", "MinimumRankId", "UpdatedBy", "UpdatedUtc") VALUES (1, {rankId}, {(long)setBy}, {now.UtcDateTime})
             ON CONFLICT ("Id") DO UPDATE SET "MinimumRankId" = EXCLUDED."MinimumRankId", "UpdatedBy" = EXCLUDED."UpdatedBy", "UpdatedUtc" = EXCLUDED."UpdatedUtc"
             """, ct);

    public async Task<string?> GetDisplayNameAsync(ulong memberId, CancellationToken ct = default)
    {
        var id = (long)memberId;
        return (await db.Set<DisplayNameRow>().AsNoTracking().FirstOrDefaultAsync(x => x.MemberId == id, ct))?.Name;
    }

    public async Task SetDisplayNameAsync(ulong memberId, string name, CancellationToken ct = default) =>
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
             INSERT INTO guides.display_names ("MemberId", "Name") VALUES ({(long)memberId}, {name})
             ON CONFLICT ("MemberId") DO UPDATE SET "Name" = EXCLUDED."Name"
             """, ct);

    public async Task<IReadOnlyList<GuideItemLink>> FindItemLinksAsync(string term, int max, CancellationToken ct = default)
    {
        var q = Normalize(term);
        var rows = await db.Set<GuideItemLinkRow>().AsNoTracking()
            .Where(x => x.NormalizedName.Contains(q))
            .OrderByDescending(x => x.NormalizedName.StartsWith(q)).ThenBy(x => x.Name)
            .Take(max).ToListAsync(ct);
        return rows.Select(r => new GuideItemLink(r.Name, r.ItemId)).ToList();
    }

    public async Task SaveItemLinkAsync(string name, int itemId, ulong memberId, DateTimeOffset now, CancellationToken ct = default) =>
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
             INSERT INTO guides.item_links ("NormalizedName", "Name", "ItemId", "CreatedBy", "CreatedUtc")
             VALUES ({Normalize(name)}, {name.Trim()}, {itemId}, {(long)memberId}, {now.UtcDateTime})
             ON CONFLICT ("NormalizedName") DO UPDATE
             SET "Name" = EXCLUDED."Name", "ItemId" = EXCLUDED."ItemId", "CreatedBy" = EXCLUDED."CreatedBy", "CreatedUtc" = EXCLUDED."CreatedUtc"
             """, ct);

    public async Task<bool> DeleteItemLinkAsync(string name, CancellationToken ct = default) =>
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""DELETE FROM guides.item_links WHERE "NormalizedName" = {Normalize(name)}""", ct) > 0;
}
