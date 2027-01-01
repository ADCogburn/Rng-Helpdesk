using Microsoft.EntityFrameworkCore;
using RngHelpdesk.Infrastructure.Persistence.Contexts;

namespace RngHelpdesk.Infrastructure.Persistence.Exports;

/// <summary>Remembers which UTC months already had their members export sent, so a month is sent once.</summary>
public interface IExportRunStore
{
    /// <summary>True for the caller that claimed the month; every later caller gets false.</summary>
    Task<bool> TryClaimAsync(DateOnly month, DateTimeOffset now, CancellationToken ct = default);

    /// <summary>Records the outcome of the claimed run.</summary>
    Task CompleteAsync(DateOnly month, int sent, int failed, CancellationToken ct = default);

    /// <summary>Gives the month back so the next check tries again (used when nobody received the file).</summary>
    Task ReleaseAsync(DateOnly month, CancellationToken ct = default);
}

public sealed class PostgresExportRunStore(AppDbContext db) : IExportRunStore
{
    public async Task<bool> TryClaimAsync(DateOnly month, DateTimeOffset now, CancellationToken ct = default) =>
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""INSERT INTO discord.export_runs ("Month", "StartedUtc") VALUES ({month}, {now.UtcDateTime}) ON CONFLICT DO NOTHING""", ct) == 1;

    public async Task CompleteAsync(DateOnly month, int sent, int failed, CancellationToken ct = default) =>
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""UPDATE discord.export_runs SET "Sent" = {sent}, "Failed" = {failed} WHERE "Month" = {month}""", ct);

    public async Task ReleaseAsync(DateOnly month, CancellationToken ct = default) =>
        await db.Database.ExecuteSqlInterpolatedAsync($"""DELETE FROM discord.export_runs WHERE "Month" = {month}""", ct);
}
