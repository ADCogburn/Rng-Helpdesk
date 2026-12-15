using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RngHelpdesk.Api.Helpers;
using RngHelpdesk.Api.Security;
using RngHelpdesk.Contracts.Dink;
using RngHelpdesk.Operations.Common;

namespace RngHelpdesk.Api.Controllers;

/// <summary>Dink routing table and ingest token. Owner and Site Administrator only.</summary>
[ApiController]
[Route("dink")]
[Authorize(Policy = AuthPolicies.OwnerOnly)]
public sealed class DinkRoutingController(
    IQueryHandler<GetDinkRoutingQuery, GetDinkRoutingResponse> getHandler,
    ICommandHandler<SaveDinkChannelCommand> saveChannelHandler,
    ICommandHandler<SetDinkTypeRouteCommand> setRouteHandler,
    ICommandHandler<RemoveDinkTypeRouteCommand> removeRouteHandler,
    ICommandHandler<RotateDinkTokenCommand, RotateDinkTokenResponse> rotateHandler) : ControllerBase
{
    public sealed record ChannelBody(string Name, string WebhookUrl);

    public sealed record TypeRouteBody(int? ChannelId, bool Drop);

    [HttpGet("routing")]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        var result = await getHandler.Handle(new GetDinkRoutingQuery(User.GetUserId()), cancellationToken);

        if (!result.Success)
            return BadRequest(result.Error);

        return Ok(result.Value);
    }

    [HttpPost("routing/channels")]
    public async Task<IActionResult> AddChannel([FromBody] ChannelBody body, CancellationToken cancellationToken)
    {
        var result = await saveChannelHandler.Handle(
            new SaveDinkChannelCommand(null, body.Name, body.WebhookUrl, User.GetUserId()), cancellationToken);

        return result.Success ? NoContent() : BadRequest(result.Error);
    }

    [HttpPut("routing/channels/{id:int}")]
    public async Task<IActionResult> UpdateChannel(int id, [FromBody] ChannelBody body, CancellationToken cancellationToken)
    {
        var result = await saveChannelHandler.Handle(
            new SaveDinkChannelCommand(id, body.Name, body.WebhookUrl, User.GetUserId()), cancellationToken);

        return result.Success ? NoContent() : BadRequest(result.Error);
    }

    /// <summary>Routes the type to a channel, or drops it when <c>drop</c> is true.</summary>
    [HttpPut("routing/types/{type}")]
    public async Task<IActionResult> SetTypeRoute(string type, [FromBody] TypeRouteBody body, CancellationToken cancellationToken)
    {
        if (body.Drop == body.ChannelId.HasValue)
            return BadRequest("Give either a channelId or drop: true.");

        var result = await setRouteHandler.Handle(
            new SetDinkTypeRouteCommand(type, body.Drop ? null : body.ChannelId, User.GetUserId()), cancellationToken);

        return result.Success ? NoContent() : BadRequest(result.Error);
    }

    /// <summary>Removes the type's entry, so it falls back to Primary.</summary>
    [HttpDelete("routing/types/{type}")]
    public async Task<IActionResult> RemoveTypeRoute(string type, CancellationToken cancellationToken)
    {
        var result = await removeRouteHandler.Handle(
            new RemoveDinkTypeRouteCommand(type, User.GetUserId()), cancellationToken);

        return result.Success ? NoContent() : BadRequest(result.Error);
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
