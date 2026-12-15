using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using RngHelpdesk.Contracts.Dink;
using RngHelpdesk.Operations.Common;

namespace RngHelpdesk.Api.Controllers;

/// <summary>Receives Dink notifications and relays them to Discord. Anonymous: Dink sends no credentials, only the URL token.</summary>
[ApiController]
[Route("dink/ingest")]
public sealed class DinkIngestController(
    ICommandHandler<IngestDinkNotificationCommand, IngestDinkNotificationResponse> handler) : ControllerBase
{
    public const string RateLimitPolicy = "dink-ingest";
    public const int MaxRequestBytes = 8 * 1024 * 1024;

    /// <summary>
    /// Dink POSTs JSON, or multipart with <c>payload_json</c> and an optional screenshot <c>file</c>.
    /// </summary>
    [HttpPost("{token}")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicy)]
    [RequestSizeLimit(MaxRequestBytes)]
    public async Task<IActionResult> Ingest(string token, CancellationToken cancellationToken)
    {
        string? payload;
        byte[]? screenshot = null;
        string? fileName = null;

        if (Request.HasFormContentType)
        {
            var form = await Request.ReadFormAsync(cancellationToken);
            payload = form["payload_json"].ToString();

            var file = form.Files.GetFile("file") ?? form.Files.FirstOrDefault();
            if (file is { Length: > 0 })
            {
                using var buffer = new MemoryStream();
                await file.CopyToAsync(buffer, cancellationToken);
                screenshot = buffer.ToArray();
                fileName = file.FileName;
            }
        }
        else
        {
            using var reader = new StreamReader(Request.Body);
            payload = await reader.ReadToEndAsync(cancellationToken);
        }

        var result = await handler.Handle(
            new IngestDinkNotificationCommand(token, payload, screenshot, fileName), cancellationToken);

        if (!result.Success)
            return StatusCode(StatusCodes.Status500InternalServerError);

        return result.Value!.Outcome switch
        {
            DinkIngestOutcome.Relayed or DinkIngestOutcome.Dropped => NoContent(),
            DinkIngestOutcome.InvalidToken => NotFound(),
            DinkIngestOutcome.InvalidPayload => BadRequest(),
            DinkIngestOutcome.RateLimited => StatusCode(StatusCodes.Status429TooManyRequests),
            DinkIngestOutcome.NoWebhook or DinkIngestOutcome.RelayFailed => StatusCode(StatusCodes.Status502BadGateway),
            _ => Forbid()
        };
    }
}
