using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RngHelpdesk.Api.Helpers;
using RngHelpdesk.Api.Security;
using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Dink;
using RngHelpdesk.Operations.Common;

namespace RngHelpdesk.Api.Controllers;

/// <summary>Dink routing table and ingest token. Owner and Site Administrator only.</summary>
[ApiController]
[Route("dink")]
[Authorize(Policy = AuthPolicies.OwnerOnly)]
public sealed class DinkRoutingController(
    IQueryHandler<GetDinkRoutingQuery, GetDinkRoutingResponse> getHandler,
    ICommandHandler<SetDinkTypeWebhookCommand> setWebhookHandler,
    ICommandHandler<SetDinkPrimaryWebhookCommand> setPrimaryHandler,
    IQueryHandler<GetDinkTokenStatusQuery, GetDinkTokenStatusResponse> tokenStatusHandler,
    IQueryHandler<GetDinkLogQuery, GetDinkLogResponse> logHandler,
    ICommandHandler<RotateDinkTokenCommand, RotateDinkTokenResponse> rotateHandler) : ControllerBase
{
    public sealed record WebhookBody(string? WebhookUrl);

    public sealed record TypeWebhookBody(string? WebhookUrl, bool Drop = false);

    /// <summary>The Primary webhook and every Dink type with its masked override.</summary>
    [HttpGet("routing")]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        var result = await getHandler.Handle(new GetDinkRoutingQuery(User.GetUserId()), cancellationToken);

        if (!result.Success)
            return BadRequest(result.Error);

        return Ok(result.Value);
    }

    /// <summary>Sets the Primary webhook, or clears it when blank.</summary>
    [HttpPut("routing/primary")]
    public async Task<IActionResult> SetPrimary([FromBody] WebhookBody body, CancellationToken cancellationToken)
    {
        var result = await setPrimaryHandler.Handle(
            new SetDinkPrimaryWebhookCommand(body.WebhookUrl, User.GetUserId()), cancellationToken);

        return result.Success ? NoContent() : BadRequest(result.Error);
    }

    /// <summary>Sets a type's override (blank = use Primary) and whether the type is dropped.</summary>
    [HttpPut("routing/types/{type}")]
    public async Task<IActionResult> SetWebhook(string type, [FromBody] TypeWebhookBody body, CancellationToken cancellationToken)
    {
        var result = await setWebhookHandler.Handle(
            new SetDinkTypeWebhookCommand(type, body.WebhookUrl, body.Drop, User.GetUserId()), cancellationToken);

        return result.Status switch
        {
            ResultStatus.Success => NoContent(),
            ResultStatus.NotFound => NotFound(result.Error),
            _ => BadRequest(result.Error)
        };
    }

    [HttpGet("token")]
    public async Task<IActionResult> TokenStatus(CancellationToken cancellationToken)
    {
        var result = await tokenStatusHandler.Handle(new GetDinkTokenStatusQuery(User.GetUserId()), cancellationToken);

        return result.Success ? Ok(result.Value) : BadRequest(result.Error);
    }

    /// <summary>Request log, newest first. <c>outcome</c> is a <c>DinkIngestOutcome</c> name; <c>accepted</c> is Relayed or Dropped.</summary>
    [HttpGet("log")]
    public async Task<IActionResult> Log(
        [FromQuery] string? outcome, [FromQuery] string? type, [FromQuery] string? rsn,
        [FromQuery] DateTimeOffset? from, [FromQuery] DateTimeOffset? to,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken cancellationToken = default)
    {
        var result = await logHandler.Handle(
            new GetDinkLogQuery(new DinkLogFilter(outcome, type, rsn, from, to), page, pageSize, User.GetUserId()),
            cancellationToken);

        return result.Success ? Ok(result.Value) : BadRequest(result.Error);
    }

    /// <summary>Issues a new ingest token and returns it once. The old token stops working at once.</summary>
    [HttpPost("token/rotate")]
    public async Task<IActionResult> RotateToken(CancellationToken cancellationToken)
    {
        var result = await rotateHandler.Handle(new RotateDinkTokenCommand(User.GetUserId()), cancellationToken);

        if (!result.Success)
            return BadRequest(result.Error);

        return Ok(result.Value);
    }
}
