using RngHelpdesk.Operations.Dink;

namespace RngHelpdesk.Api.Dink;

/// <summary>Checks at startup and then hourly whether the collection log rarity data is a week old, and refreshes it if so.</summary>
public sealed class ClogRarityWorker(IServiceScopeFactory scopes, ILogger<ClogRarityWorker> logger) : BackgroundService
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
                var refreshed = await scope.ServiceProvider.GetRequiredService<ClogRarityRefresher>().RefreshIfDueAsync(stoppingToken);
                logger.LogInformation(refreshed ? "Collection log rarity data refreshed." : "Collection log rarity data is current or could not be fetched.");
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Collection log rarity refresh failed.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
