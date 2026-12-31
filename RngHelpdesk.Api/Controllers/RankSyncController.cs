using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RngHelpdesk.Api.Helpers;
using RngHelpdesk.Api.Security;
using RngHelpdesk.Contracts.Ranks;
using RngHelpdesk.Operations.Common;

namespace RngHelpdesk.Api.Controllers;

/// <summary>Members whose site rank differs from their clan role in Wise Old Man. Any staff role.</summary>
[ApiController]
[Route("admin/rank-sync")]
[Authorize(Policy = AuthPolicies.AdminPlus)]
public sealed class RankSyncController(IQueryHandler<GetRankSyncQuery, RankSyncView> handler) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        var result = await handler.Handle(new GetRankSyncQuery { ActingUserId = User.GetUserId() }, cancellationToken);
        return result.Success ? Ok(result.Value) : BadRequest(result.Error);
    }
}
