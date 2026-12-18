using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using RngHelpdesk.Api.Discord;

namespace RngHelpdesk.Api.Controllers;

/// <summary>The endpoint Discord calls for slash commands. Anonymous: Discord's Ed25519 signature is the credential.</summary>
[ApiController]
[Route("discord/interactions")]
public sealed class DiscordInteractionsController(
    IOptions<DiscordOptions> options,
    IDiscordSignatureVerifier verifier,
    DiscordInteractionHandler handler) : ControllerBase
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
        return response is null ? BadRequest() : Content(response.ToJsonString(), "application/json");
    }
}
