using RngHelpdesk.Operations.Newsletters;

namespace RngHelpdesk.Api.Newsletters;

/// <summary>Hourly: creates last month's newsletter draft once, when a news channel is configured.</summary>
public sealed class NewsletterDraftWorker(IServiceScopeFactory scopes, TimeProvider clock, ILogger<NewsletterDraftWorker> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromHours(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);

        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<NewsletterDraftRunner>().RunAsync(clock.GetUtcNow(), stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Newsletter draft run failed.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
