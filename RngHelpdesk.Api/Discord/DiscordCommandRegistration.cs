using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.Extensions.Options;

namespace RngHelpdesk.Api.Discord;

/// <summary>Bulk-overwrites the application's global slash commands, which makes registering idempotent.</summary>
public sealed class DiscordCommandRegistrar(
    HttpClient http,
    IOptions<DiscordOptions> options,
    IReadOnlyList<DiscordCommand> commands)
{
    public async Task RegisterAsync(CancellationToken ct)
    {
        var settings = options.Value;
        using var request = new HttpRequestMessage(HttpMethod.Put, $"applications/{settings.ApplicationId}/commands")
        {
            Content = JsonContent.Create(commands.Select(c => new { name = c.Name, description = c.Description, type = 1 }))
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bot", settings.BotToken);

        using var response = await http.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();
    }
}

/// <summary>Registers commands once at startup without delaying it; a Discord outage is logged and ignored.</summary>
public sealed class DiscordCommandRegistrationService(
    IServiceScopeFactory scopes,
    IOptions<DiscordOptions> options,
    ILogger<DiscordCommandRegistrationService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.IsConfigured)
        {
            logger.LogInformation("Discord is not configured; the interactions endpoint is disabled.");
            return;
        }

        try
        {
            using var scope = scopes.CreateScope();
            await scope.ServiceProvider.GetRequiredService<DiscordCommandRegistrar>().RegisterAsync(stoppingToken);
            logger.LogInformation("Registered Discord slash commands.");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Could not register Discord slash commands; continuing without.");
        }
    }
}
