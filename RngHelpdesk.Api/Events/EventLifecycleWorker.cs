using RngHelpdesk.Operations.Events;

namespace RngHelpdesk.Api.Events;

/// <summary>Runs <see cref="EventLifecycle"/> every minute: events start, end and, once final data exists, award points.</summary>
public sealed class EventLifecycleWorker(IServiceScopeFactory scopes, TimeProvider clock, ILogger<EventLifecycleWorker> logger)
    : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);

        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<EventLifecycle>().AdvanceAsync(clock.GetUtcNow(), stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Event lifecycle run failed.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
