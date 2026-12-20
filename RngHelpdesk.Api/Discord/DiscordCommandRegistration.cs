using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;

namespace RngHelpdesk.Api.Discord;

/// <summary>Bulk-overwrites the application's global slash commands, which makes registering idempotent.</summary>
public sealed class DiscordCommandRegistrar(
    HttpClient http,
    IOptions<DiscordOptions> options,
    IReadOnlyList<DiscordCommand> commands)
{
    /// <summary>Optional fields are left out rather than sent as null, which Discord can reject for the whole bulk overwrite.</summary>
    public static JsonArray Payload(IEnumerable<DiscordCommand> commands) => new(commands.Select(c =>
    {
        var command = new JsonObject { ["name"] = c.Name, ["description"] = c.Description, ["type"] = 1 };
        if (c.Options is { Count: > 0 })
            command["options"] = new JsonArray(c.Options.Select(o =>
            {
                var option = new JsonObject { ["name"] = o.Name, ["description"] = o.Description, ["type"] = o.Type, ["required"] = o.Required };
                if (o.MaxLength is { } max) option["max_length"] = max;
                return (JsonNode)option;
            }).ToArray());
        return (JsonNode)command;
    }).ToArray());

    public async Task RegisterAsync(CancellationToken ct)
    {
        var settings = options.Value;
        using var request = new HttpRequestMessage(HttpMethod.Put, $"applications/{settings.ApplicationId}/commands")
        {
            Content = JsonContent.Create(Payload(commands))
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
