using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RngHelpdesk.Api.DTOs;
using RngHelpdesk.Api.Helpers;
using RngHelpdesk.Api.Security;
using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Common.Ranks;
using RngHelpdesk.Contracts.Common.Ranks.Commands;
using RngHelpdesk.Contracts.Common.Ranks.Queries;
using RngHelpdesk.Operations.Common;

namespace RngHelpdesk.Api.Controllers;

[ApiController]
[Authorize(Policy = AuthPolicies.OwnerOnly)]
[Route("[controller]")]
public sealed class RankThresholdsController(
    IQueryHandler<GetRankThresholdsQuery, GetRankThresholdsResponse> getRankThresholdsHandler,
    ICommandHandler<UpdateRankThresholdCommand> updateRankThresholdHandler,
    ICommandHandler<AddPointRankCommand, RankRef> addPointRankHandler,
    ICommandHandler<RenamePointRankCommand> renamePointRankHandler,
    ICommandHandler<SetPointRankIconCommand> setPointRankIconHandler,
    ICommandHandler<DeletePointRankCommand> deletePointRankHandler) : ControllerBase
{
    /// <summary>
    /// Gets every rank's configured clan-point threshold.
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<GetRankThresholdsResponse>> GetRankThresholds(CancellationToken cancellationToken)
    {
        var result = await getRankThresholdsHandler.Handle(new GetRankThresholdsQuery(), cancellationToken);

        if (!result.Success)
            return BadRequest(result.Error);

        return Ok(result.Value);
    }

    /// <summary>
    /// Updates the clan-point threshold of a point rank, addressed by its id.
    /// </summary>
    [HttpPut("{id:int}")]
    public Task<IActionResult> UpdatePointRankThreshold(int id, [FromBody] UpdateRankThresholdDto request, CancellationToken cancellationToken) =>
        UpdateAsync(new RankRef(id, string.Empty), request, cancellationToken);

    /// <summary>
    /// Updates the promotion guide of a staff rank, addressed by its fixed name.
    /// </summary>
    [HttpPut("staff/{name}")]
    public Task<IActionResult> UpdateStaffRankThreshold(string name, [FromBody] UpdateRankThresholdDto request, CancellationToken cancellationToken) =>
        UpdateAsync(new RankRef(null, name), request, cancellationToken);

    /// <summary>
    /// Adds a point rank. Owner and Site Administrator only; takes effect immediately.
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> AddPointRank([FromBody] AddPointRankDto request, CancellationToken cancellationToken)
    {
        var result = await addPointRankHandler.Handle(
            new AddPointRankCommand(request.Name, request.PointsRequired, User.GetUserId()), cancellationToken);

        if (!result.Success)
            return BadRequest(result.Error);

        return Ok(result.Value);
    }

    /// <summary>
    /// Renames a point rank. Owner and Site Administrator only; takes effect immediately.
    /// </summary>
    [HttpPut("{id:int}/name")]
    public async Task<IActionResult> RenamePointRank(int id, [FromBody] RenamePointRankDto request, CancellationToken cancellationToken)
    {
        var result = await renamePointRankHandler.Handle(
            new RenamePointRankCommand(id, request.Name, User.GetUserId()), cancellationToken);

        return result.Status switch
        {
            ResultStatus.Success => NoContent(),
            ResultStatus.NotFound => NotFound(result.Error),
            _ => BadRequest(result.Error)
        };
    }

    /// <summary>
    /// Sets or clears a point rank's preset icon. Owner and Site Administrator only; takes effect immediately.
    /// </summary>
    [HttpPut("{id:int}/icon")]
    public async Task<IActionResult> SetPointRankIcon(int id, [FromBody] SetPointRankIconDto request, CancellationToken cancellationToken)
    {
        var result = await setPointRankIconHandler.Handle(
            new SetPointRankIconCommand(id, request.Icon, User.GetUserId()), cancellationToken);

        return result.Status switch
        {
            ResultStatus.Success => NoContent(),
            ResultStatus.NotFound => NotFound(result.Error),
            _ => BadRequest(result.Error)
        };
    }

    /// <summary>
    /// Deletes a point rank: its members resolve to the next lower rank. Owner and Site Administrator only.
    /// </summary>
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> DeletePointRank(int id, CancellationToken cancellationToken)
    {
        var result = await deletePointRankHandler.Handle(
            new DeletePointRankCommand(id, User.GetUserId()), cancellationToken);

        return result.Status switch
        {
            ResultStatus.Success => NoContent(),
            ResultStatus.NotFound => NotFound(result.Error),
            _ => BadRequest(result.Error)
        };
    }

    private async Task<IActionResult> UpdateAsync(RankRef rank, UpdateRankThresholdDto request, CancellationToken cancellationToken)
    {
        var command = new UpdateRankThresholdCommand
        (
            Rank: rank,
            PointsRequired: request.PointsRequired,
            ActingUserId: User.GetUserId()
        );

        var result = await updateRankThresholdHandler.Handle(command, cancellationToken);

        if (!result.Success)
            return BadRequest(result.Error);

        return NoContent();
    }
}
