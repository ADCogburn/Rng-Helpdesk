using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RngHelpdesk.Api.Helpers;
using RngHelpdesk.Api.Security;
using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Points;
using RngHelpdesk.Operations.Common;

namespace RngHelpdesk.Api.Controllers;

/// <summary>The monthly activity award settings. Owner and Site Administrator only (also re-checked in the handlers).</summary>
[ApiController]
[Route("activity-points/settings")]
[Authorize(Policy = AuthPolicies.OwnerOnly)]
public sealed class ActivityPointsController(
    IQueryHandler<GetActivityPointsSettingsQuery, ActivityPointsSettingsView> getHandler,
    ICommandHandler<SaveActivityPointsSettingsCommand> saveHandler) : ControllerBase
{
    public sealed record SaveRequest(int MinimumXp, int Points);

    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        var result = await getHandler.Handle(new GetActivityPointsSettingsQuery { ActingUserId = User.GetUserId() }, cancellationToken);
        return result.Success ? Ok(result.Value) : BadRequest(result.Error);
    }

    [HttpPut]
    public async Task<IActionResult> Save([FromBody] SaveRequest request, CancellationToken cancellationToken)
    {
        var result = await saveHandler.Handle(
            new SaveActivityPointsSettingsCommand(request.MinimumXp, request.Points, User.GetUserId()), cancellationToken);
        return result.Success ? NoContent() : BadRequest(result.Error);
    }
}
