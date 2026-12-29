using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using System.Text.Json.Nodes;
using RngHelpdesk.Api.Discord;
using RngHelpdesk.Api.Discord.Applications;

namespace RngHelpdesk.Api.Controllers;

/// <summary>The endpoint Discord calls for slash commands. Anonymous: Discord's Ed25519 signature is the credential.</summary>
[ApiController]
[DisableRateLimiting]
[Route("discord/interactions")]
public sealed class DiscordInteractionsController(
    IOptions<DiscordOptions> options,
    IDiscordSignatureVerifier verifier,
    DiscordInteractionHandler handler,
    IDiscordApi discordApi,
    ILogger<DiscordInteractionsController> logger) : ControllerBase
{
    [HttpPost]
    [AllowAnonymous]
    [RequestSizeLimit(64 * 1024)]
    public async Task<IActionResult> Post(CancellationToken cancellationToken)
    {
        if (!options.Value.IsConfigured)
            return NotFound();

        using var buffer = new MemoryStream();
        await Request.Body.CopyToAsync(buffer, cancellationToken);
        var body = buffer.ToArray();

        if (!verifier.IsValid(Request.Headers["X-Signature-Ed25519"], Request.Headers["X-Signature-Timestamp"], body))
            return Unauthorized();

        var response = await handler.HandleAsync(System.Text.Encoding.UTF8.GetString(body), cancellationToken);
        if (response is null)
            return BadRequest();

        // The Worker already answered Discord ("thinking") while this container started, so the answer
        // is delivered by editing that reply instead of by this response.
        if (Request.Headers["X-Deferred-Interaction"] == "1")
        {
            await CompleteDeferredAsync(System.Text.Encoding.UTF8.GetString(body), response, cancellationToken);
            return NoContent();
        }

        return Content(response.ToJsonString(), "application/json");
    }

    private async Task CompleteDeferredAsync(string body, JsonObject response, CancellationToken ct)
    {
        var token = JsonNode.Parse(body)?["token"]?.GetValue<string>();
        var type = response["type"]?.GetValue<int>();
        if (string.IsNullOrEmpty(token) || type is DeferredChannelMessage or DeferredUpdateMessage)
            return; // a deferred reply (/export, a modal submit, a button) edits its own answer when done

        // A button press was answered with a deferred update of the review message: a refusal must not overwrite it.
        if (JsonNode.Parse(body)?["type"]?.GetValue<int>() == MessageComponent)
        {
            try
            {
                if (type == ChannelMessage && response["data"]?["content"]?.GetValue<string>() is { } text)
                    await discordApi.FollowUpAsync(token, text, ct);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Could not send the deferred Discord follow-up");
            }
            return;
        }

        try
        {
            // Only a plain message can be shown here; anything else (a modal) needs a fresh interaction.
            var edit = type == ChannelMessage && response["data"] is JsonObject data
                ? new JsonObject { ["content"] = data["content"]?.DeepClone(), ["embeds"] = data["embeds"]?.DeepClone(), ["components"] = data["components"]?.DeepClone() }
                : new JsonObject { ["content"] = "The site was asleep when you asked. Please run the command again." };
            await discordApi.EditOriginalResponseAsync(token, edit, ct);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not edit the deferred Discord reply");
        }
    }

    private const int ChannelMessage = 4;
    private const int DeferredChannelMessage = 5;
    private const int DeferredUpdateMessage = 6;
    private const int MessageComponent = 3;
}
