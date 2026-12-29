using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using RngHelpdesk.Api.Security;
using RngHelpdesk.Contracts.Public;
using RngHelpdesk.Operations.Common;

namespace RngHelpdesk.Api.Controllers;

/// <summary>Anonymous: the landing page's current event. RSNs and numbers only, no member ids.</summary>
[ApiController]
[AllowAnonymous]
[EnableRateLimiting(ApiRateLimiting.PublicPolicy)]
[Route("public/current-event")]
public sealed class PublicEventController(
    IQueryHandler<GetPublicCurrentEventQuery, GetPublicCurrentEventResponse> handler) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<GetPublicCurrentEventResponse>> Get(CancellationToken cancellationToken)
    {
        var result = await handler.Handle(new GetPublicCurrentEventQuery(), cancellationToken);
        return result.Success ? Ok(result.Value) : BadRequest(result.Error);
    }
}
