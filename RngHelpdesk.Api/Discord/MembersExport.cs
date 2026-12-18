using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;
using RngHelpdesk.Contracts.Security;
using RngHelpdesk.Infrastructure.Users;

namespace RngHelpdesk.Api.Discord;

/// <summary>Sends a file to one person as a direct message from the bot. Never posts to a channel.</summary>
public interface IDiscordDirectMessenger
{
    /// <summary>False when Discord refuses (for example the person blocks DMs); never throws for that.</summary>
    Task<bool> SendFileAsync(ulong userId, string content, string fileName, byte[] file, CancellationToken ct);
}

public sealed class HttpDiscordDirectMessenger(
    HttpClient http,
    IOptions<DiscordOptions> options,
    ILogger<HttpDiscordDirectMessenger> logger) : IDiscordDirectMessenger
{
    public async Task<bool> SendFileAsync(ulong userId, string content, string fileName, byte[] file, CancellationToken ct)
    {
        try
        {
            using var open = new HttpRequestMessage(HttpMethod.Post, "users/@me/channels")
            {
                Content = JsonContent.Create(new { recipient_id = userId.ToString() })
            };
            Authorize(open);
            using var opened = await http.SendAsync(open, ct);
            opened.EnsureSuccessStatusCode();
            var channelId = (await opened.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("id").GetString();

            var fileContent = new ByteArrayContent(file);
            fileContent.Headers.ContentType = new MediaTypeHeaderValue("text/csv");
            using var form = new MultipartFormDataContent
            {
                { JsonContent.Create(new { content, attachments = new[] { new { id = 0, filename = fileName } } }), "payload_json" },
                { fileContent, "files[0]", fileName }
            };
            using var post = new HttpRequestMessage(HttpMethod.Post, $"channels/{channelId}/messages") { Content = form };
            Authorize(post);
            using var sent = await http.SendAsync(post, ct);
            sent.EnsureSuccessStatusCode();
            return true;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException)
        {
            logger.LogWarning(ex, "Could not DM the members export to {UserId}.", userId);
            return false;
        }
    }

    private void Authorize(HttpRequestMessage request) =>
        request.Headers.Authorization = new AuthenticationHeaderValue("Bot", options.Value.BotToken);
}

/// <summary>Builds the members CSV from the projections and DMs it to Owners and Site Administrators.</summary>
public sealed class MembersExportService(
    IUserSummaryReadStore users,
    IDiscordDirectMessenger messenger,
    TimeProvider clock)
{
    public async Task<bool> SendToAsync(ulong recipientId, string intro, CancellationToken ct)
    {
        var members = await users.GetAllAsync(ct);
        var now = clock.GetUtcNow();
        return await messenger.SendFileAsync(recipientId, intro, MembersCsv.FileName(now), MembersCsv.Build(members), ct);
    }

    /// <summary>DMs every active Owner and Site Administrator. A failure for one person does not stop the rest.</summary>
    public async Task<(int Sent, int Failed)> SendToOwnersAsync(CancellationToken ct)
    {
        var recipients = (await users.GetAllAsync(ct)).Where(u => u.IsActive && u.AppRole.HasOwnerAccess()).ToList();
        int sent = 0, failed = 0;
        foreach (var owner in recipients)
        {
            if (await SendToAsync(owner.UserId, "Monthly members export.", ct)) sent++; else failed++;
        }
        return (sent, failed);
    }
}

/// <summary>Starts an /export after the interaction has been acknowledged, then edits the reply with the outcome.</summary>
public interface IExportCommandRunner
{
    void Start(ulong callerId, string interactionToken);
}

public sealed class ExportCommandRunner(
    IServiceScopeFactory scopes,
    IHttpClientFactory httpFactory,
    IOptions<DiscordOptions> options,
    ILogger<ExportCommandRunner> logger) : IExportCommandRunner
{
    public const string HttpClientName = "discord-followup";

    public void Start(ulong callerId, string interactionToken) => _ = Task.Run(async () =>
    {
        var message = "I couldn't send the export.";
        try
        {
            using var scope = scopes.CreateScope();
            var sent = await scope.ServiceProvider.GetRequiredService<MembersExportService>()
                .SendToAsync(callerId, "Members export.", CancellationToken.None);
            message = sent ? "Sent to your DMs." : "I couldn't DM you. Allow direct messages from server members, then run /export again.";
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "The /export command failed.");
        }

        try
        {
            using var response = await httpFactory.CreateClient(HttpClientName).PatchAsJsonAsync(
                $"webhooks/{options.Value.ApplicationId}/{interactionToken}/messages/@original", new { content = message });
            response.EnsureSuccessStatusCode();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not edit the /export reply.");
        }
    });
}
