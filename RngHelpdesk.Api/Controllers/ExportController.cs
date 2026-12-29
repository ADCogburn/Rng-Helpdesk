using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using RngHelpdesk.Api.Discord;
using RngHelpdesk.Api.Security;

namespace RngHelpdesk.Api.Controllers;

/// <summary>Called monthly by a GitHub Actions cron. Anonymous: the shared <c>Export:TriggerKey</c> is the credential.</summary>
[ApiController]
[Route("export")]
public sealed class ExportController(
    IOptions<ExportOptions> options,
    IOptions<DiscordOptions> discord,
    MembersExportService export) : ControllerBase
{
    [HttpPost("monthly")]
    [AllowAnonymous]
    [EnableRateLimiting(ApiRateLimiting.ExportPolicy)]
    public async Task<IActionResult> Monthly(CancellationToken cancellationToken)
    {
        var key = options.Value.TriggerKey;
        if (string.IsNullOrWhiteSpace(key) || !discord.Value.IsConfigured)
            return NotFound();

        var supplied = Request.Headers["X-Export-Key"].ToString();
        if (!CryptographicOperations.FixedTimeEquals(SHA256.HashData(Encoding.UTF8.GetBytes(supplied)), SHA256.HashData(Encoding.UTF8.GetBytes(key))))
            return Unauthorized();

        var (sent, failed) = await export.SendToOwnersAsync(cancellationToken);
        return Ok(new { sent, failed });
    }
}
