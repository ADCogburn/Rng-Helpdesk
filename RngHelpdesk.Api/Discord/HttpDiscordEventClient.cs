using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;
using RngHelpdesk.Contracts.Events;

namespace RngHelpdesk.Api.Discord;

/// <summary>Discord REST (bot token, no gateway) for clan events. Any failure surfaces as <see cref="DiscordEventException"/>.</summary>
public sealed class HttpDiscordEventClient(HttpClient http, IOptions<DiscordOptions> options) : IDiscordEventClient
{
    private const int EntityTypeExternal = 3;
    private const int PrivacyGuildOnly = 2;
    private string? _guildId;

    private DiscordOptions Options => options.Value;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(Options.BotToken) && !string.IsNullOrWhiteSpace(Options.AnnouncementChannelId);

    public async Task<string> CreateScheduledEventAsync(DiscordScheduledEventSpec spec, CancellationToken ct = default)
    {
        var body = await SendAsync(HttpMethod.Post, $"guilds/{await GuildIdAsync(ct)}/scheduled-events", Body(spec, create: true), ct);
        return body?["id"]?.GetValue<string>() ?? throw new DiscordEventException("Discord's answer to creating the event had no id.");
    }

    public async Task EditScheduledEventAsync(string scheduledEventId, DiscordScheduledEventSpec spec, CancellationToken ct = default) =>
        await SendAsync(HttpMethod.Patch, $"guilds/{await GuildIdAsync(ct)}/scheduled-events/{scheduledEventId}", Body(spec, create: false), ct,
            missingIsOk: false);

    public async Task DeleteScheduledEventAsync(string scheduledEventId, CancellationToken ct = default) =>
        await SendAsync(HttpMethod.Delete, $"guilds/{await GuildIdAsync(ct)}/scheduled-events/{scheduledEventId}", null, ct, missingIsOk: true);

    public async Task PostAnnouncementAsync(string content, CancellationToken ct = default) =>
        await SendAsync(HttpMethod.Post, $"channels/{Options.AnnouncementChannelId}/messages",
            new JsonObject { ["content"] = content, ["allowed_mentions"] = new JsonObject { ["parse"] = new JsonArray() } }, ct);

    private static JsonObject Body(DiscordScheduledEventSpec spec, bool create)
    {
        var body = new JsonObject
        {
            ["name"] = spec.Name,
            ["description"] = spec.Description,
            ["scheduled_end_time"] = spec.EndsAt.UtcDateTime.ToString("o")
        };

        // A started event's start cannot change.
        if (create || !spec.Started)
            body["scheduled_start_time"] = spec.StartsAt.UtcDateTime.ToString("o");

        if (create)
        {
            body["privacy_level"] = PrivacyGuildOnly;
            body["entity_type"] = EntityTypeExternal;
            body["entity_metadata"] = new JsonObject { ["location"] = "Old School RuneScape" };
        }

        return body;
    }

    /// <summary>The server of the announcement channel; scheduled events belong to a server, not a channel.</summary>
    private async Task<string> GuildIdAsync(CancellationToken ct)
    {
        if (_guildId is not null)
            return _guildId;

        var channel = await SendAsync(HttpMethod.Get, $"channels/{Options.AnnouncementChannelId}", null, ct);
        return _guildId = channel?["guild_id"]?.GetValue<string>()
            ?? throw new DiscordEventException("The announcement channel is not in a server.");
    }

    private async Task<JsonObject?> SendAsync(HttpMethod method, string url, JsonObject? body, CancellationToken ct, bool missingIsOk = false)
    {
        try
        {
            using var request = new HttpRequestMessage(method, url);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bot", Options.BotToken);
            if (body is not null) request.Content = JsonContent.Create(body);

            using var response = await http.SendAsync(request, ct);

            if (missingIsOk && response.StatusCode == HttpStatusCode.NotFound)
                return null;

            if (!response.IsSuccessStatusCode)
            {
                var text = await response.Content.ReadAsStringAsync(ct);
                throw new DiscordEventException($"Discord answered {(int)response.StatusCode}: {(text.Length > 300 ? text[..300] : text)}");
            }

            return response.Content.Headers.ContentLength == 0 || response.StatusCode == HttpStatusCode.NoContent
                ? null
                : await response.Content.ReadFromJsonAsync<JsonObject>(ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            throw new DiscordEventException($"Discord could not be reached: {ex.Message}", ex);
        }
    }
}
