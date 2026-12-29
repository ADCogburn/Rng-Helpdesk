using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using RngHelpdesk.Api.Helpers;
using RngHelpdesk.Api.Security;
using RngHelpdesk.Contracts.Dink;
using RngHelpdesk.Operations.Common;

namespace RngHelpdesk.Api.Controllers;

/// <summary>Serves the config Dink fetches at startup, and lets Owner-level staff replace it.</summary>
[ApiController]
[Route("dink/config")]
public sealed class DinkConfigController(
    IQueryHandler<GetDinkConfigQuery, GetDinkConfigResponse> getHandler,
    ICommandHandler<SaveDinkConfigCommand> saveHandler) : ControllerBase
{
    /// <summary>
    /// The current Dink config as raw JSON. Anonymous: Dink sends no credentials and fetches one URL.
    /// </summary>
    [HttpGet]
    [AllowAnonymous]
    [EnableRateLimiting(ApiRateLimiting.PublicPolicy)]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        var result = await getHandler.Handle(new GetDinkConfigQuery(), cancellationToken);

        if (!result.Success)
            return BadRequest(result.Error);

        return Content(result.Value!.Json, "application/json");
    }

    /// <summary>Replaces the config with the raw JSON request body. Owner and Site Administrator only.</summary>
    [HttpPut]
    [Authorize(Policy = AuthPolicies.OwnerOnly)]
    public async Task<IActionResult> Save(CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(Request.Body);
        var json = await reader.ReadToEndAsync(cancellationToken);

        var result = await saveHandler.Handle(new SaveDinkConfigCommand(json, User.GetUserId()), cancellationToken);

        if (!result.Success)
            return BadRequest(result.Error);

        return NoContent();
    }
}
