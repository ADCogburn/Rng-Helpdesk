namespace RngHelpdesk.Api.Discord.Applications;

/// <summary>Runs work after Discord's 3 second window, in a scope of its own.</summary>
public interface IDiscordBackground
{
    void Run(Func<IServiceProvider, CancellationToken, Task> work);
}

public sealed class DiscordBackground(
    IServiceScopeFactory scopes,
    IHostApplicationLifetime lifetime,
    ILogger<DiscordBackground> logger) : IDiscordBackground
{
    public void Run(Func<IServiceProvider, CancellationToken, Task> work) => _ = Task.Run(async () =>
    {
        try
        {
            using var scope = scopes.CreateScope();
            await work(scope.ServiceProvider, lifetime.ApplicationStopping);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Background Discord work failed.");
        }
    });
}
