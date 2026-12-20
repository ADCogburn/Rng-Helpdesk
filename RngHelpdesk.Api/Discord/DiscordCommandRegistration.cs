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
            Content = JsonContent.Create(commands.Select(c => new
            {
                name = c.Name,
                description = c.Description,
                type = 1,
                options = c.Options?.Select(o => new
                {
                    name = o.Name,
                    description = o.Description,
                    type = o.Type,
                    required = o.Required,
                    max_length = o.MaxLength
                })
            }))
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bot", settings.BotToken);

        using var response = await http.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
        {
            var detail = await response.Content.ReadAsStringAsync(ct);
            throw new HttpRequestException($"Discord answered {(int)response.StatusCode}: {(detail.Length > 500 ? detail[..500] : detail)}");
        }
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

        // A failed attempt (Discord hiccup, rate limit) is retried, since a container only registers when it starts.
        TimeSpan[] waits = [TimeSpan.Zero, TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(30), TimeSpan.FromMinutes(2)];
        for (var attempt = 0; attempt < waits.Length; attempt++)
        {
            try
            {
                await Task.Delay(waits[attempt], stoppingToken);
                using var scope = scopes.CreateScope();
                await scope.ServiceProvider.GetRequiredService<DiscordCommandRegistrar>().RegisterAsync(stoppingToken);
                logger.LogInformation("Registered {Count} Discord slash commands.", DiscordCommands.All.Count);
                return;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Could not register Discord slash commands (attempt {Attempt} of {Max}).", attempt + 1, waits.Length);
            }
        }
    }
}
