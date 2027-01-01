using Microsoft.Extensions.Options;
using RngHelpdesk.Infrastructure.Persistence.Exports;
using RngHelpdesk.Operations.Common;

namespace RngHelpdesk.Api.Discord;

/// <summary>
/// Sends this month's members export once it is the 1st, 14:00 UTC or later. The month is claimed in
/// <c>discord.export_runs</c> before sending, so a restart, a late start or several checks never send it twice.
/// Off while Discord is not configured.
/// </summary>
public sealed class MonthlyExportRunner(
    IExportRunStore store, MembersExportService export, IOptions<DiscordOptions> discord, ILogger<MonthlyExportRunner> logger)
{
    public static readonly TimeSpan SendAfter = TimeSpan.FromHours(14);

    /// <summary>True when this run sent the month's export.</summary>
    public async Task<bool> RunAsync(DateTimeOffset now, CancellationToken ct = default)
    {
        if (!discord.Value.IsConfigured)
            return false;

        var month = MonthWindow.Of(now);
        if (now < month.Start + SendAfter)
            return false;

        var monthStart = DateOnly.FromDateTime(month.Start.UtcDateTime);
        if (!await store.TryClaimAsync(monthStart, now, ct))
            return false;

        try
        {
            var (sent, failed) = await export.SendToOwnersAsync(ct);
            if (sent == 0)
            {
                // Nobody got it (no recipients, or every DM failed): try again at the next check.
                await store.ReleaseAsync(monthStart, CancellationToken.None);
                logger.LogWarning("The monthly members export for {Month:yyyy-MM} reached nobody ({Failed} failed); it will be retried.", month.Start, failed);
                return false;
            }

            await store.CompleteAsync(monthStart, sent, failed, CancellationToken.None);
            logger.LogInformation("Sent the monthly members export for {Month:yyyy-MM}: {Sent} sent, {Failed} failed.", month.Start, sent, failed);
            return true;
        }
        catch
        {
            await store.ReleaseAsync(monthStart, CancellationToken.None);
            throw;
        }
    }
}

/// <summary>Hourly check (and once at startup, which is the catch-up after the container slept through the 1st).</summary>
public sealed class MonthlyExportWorker(IServiceScopeFactory scopes, TimeProvider clock, ILogger<MonthlyExportWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1));
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<MonthlyExportRunner>().RunAsync(clock.GetUtcNow(), stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Monthly members export run failed.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
