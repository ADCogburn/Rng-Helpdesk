using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;
using RngHelpdesk.Api.Discord.Applications;
using RngHelpdesk.Contracts.Newsletters;

namespace RngHelpdesk.Api.Discord;

/// <summary>Posts a newsletter as one embed (title + description) to <c>Discord:NewsChannelId</c> with the bot token.</summary>
public sealed class DiscordNewsletterPoster(IDiscordApi api, IOptions<DiscordOptions> options) : INewsletterPoster
{
    private const int Blurple = 0x5865F2;

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(options.Value.NewsChannelId) && !string.IsNullOrWhiteSpace(options.Value.BotToken);

    public Task<string> PostAsync(string title, string body, CancellationToken ct = default) =>
        api.PostChannelMessageAsync(options.Value.NewsChannelId, new JsonObject
        {
            ["embeds"] = new JsonArray(new JsonObject { ["title"] = title, ["description"] = body, ["color"] = Blurple })
        }, ct);
}
