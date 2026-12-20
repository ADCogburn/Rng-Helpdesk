using Microsoft.Extensions.Logging;
using RngHelpdesk.Contracts.Newsletters;
using RngHelpdesk.Operations.Common;
using RngHelpdesk.Operations.Points;

namespace RngHelpdesk.Operations.Newsletters;

/// <summary>
/// Creates last month's newsletter draft. Run hourly: the month is the key, so a restart or a missed 1st creates the draft
/// at the next check and never twice. Off (creates nothing) while no news channel is configured.
/// </summary>
public sealed class NewsletterDraftRunner(
    INewsletterStore store, INewsletterPoster poster, NewsletterDraftBuilder builder, ILogger<NewsletterDraftRunner> logger)
{
    /// <summary>True when this run created the draft.</summary>
    public async Task<bool> RunAsync(DateTimeOffset now, CancellationToken ct = default)
    {
        if (!poster.IsConfigured)
            return false;

        var month = ActivityPointsRunner.PreviousMonth(now);
        var monthStart = DateOnly.FromDateTime(month.Start.UtcDateTime);

        if (await store.GetAsync(monthStart, ct) is not null)
            return false;

        var (title, body) = await builder.BuildAsync(month, ct);
        var created = await store.TryCreateAsync(monthStart, title, body, now, ct);

        if (created)
            logger.LogInformation("Created the newsletter draft for {Month:yyyy-MM}.", month.Start);

        return created;
    }
}
