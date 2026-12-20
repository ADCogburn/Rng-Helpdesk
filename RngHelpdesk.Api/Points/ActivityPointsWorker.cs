using RngHelpdesk.Operations.Points;

namespace RngHelpdesk.Api.Points;

/// <summary>Hourly: once a month has ended and not been awarded, pays its activity points. A Wise Old Man outage just retries next hour.</summary>
public sealed class ActivityPointsWorker(IServiceScopeFactory scopes, TimeProvider clock, ILogger<ActivityPointsWorker> logger) : BackgroundService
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
                await scope.ServiceProvider.GetRequiredService<ActivityPointsRunner>().RunAsync(clock.GetUtcNow(), stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Activity points run failed.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
