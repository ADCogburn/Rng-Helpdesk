using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RngHelpdesk.Api.Helpers;
using RngHelpdesk.Api.Security;
using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Points;
using RngHelpdesk.Operations.Common;

namespace RngHelpdesk.Api.Controllers;

/// <summary>Recent point changes across all members. Any staff role (re-checked in the handler).</summary>
[ApiController]
[Route("recent-changes")]
[Authorize(Policy = AuthPolicies.AdminPlus)]
public sealed class RecentChangesController(
    IQueryHandler<GetRecentPointChangesQuery, IReadOnlyList<RecentPointChangeView>> handler) : ControllerBase
{
    [HttpGet("points")]
    public async Task<IActionResult> Points([FromQuery] int take = 200, CancellationToken cancellationToken = default)
    {
        var result = await handler.Handle(new GetRecentPointChangesQuery { ActingUserId = User.GetUserId(), Take = take }, cancellationToken);
        return result.Success ? Ok(result.Value) : BadRequest(result.Error);
    }
}
