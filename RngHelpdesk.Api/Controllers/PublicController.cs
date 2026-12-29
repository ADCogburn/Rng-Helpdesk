using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using RngHelpdesk.Api.Security;
using RngHelpdesk.Contracts.Public;
using RngHelpdesk.Operations.Common;

namespace RngHelpdesk.Api.Controllers;

/// <summary>
/// Anonymous, read-only endpoints for the public landing page. Responses never include user
/// ids or Discord data.
/// </summary>
[ApiController]
[AllowAnonymous]
[EnableRateLimiting(ApiRateLimiting.PublicPolicy)]
[Route("public")]
public sealed class PublicController(
    IQueryHandler<GetPublicOverviewQuery, GetPublicOverviewResponse> getOverviewHandler,
    IQueryHandler<GetPublicRanksQuery, GetPublicRanksResponse> getRanksHandler,
    IQueryHandler<GetPublicBigDropsQuery, GetPublicBigDropsResponse> getBigDropsHandler,
    IQueryHandler<GetPublicLootHiscoresQuery, GetPublicLootHiscoresResponse> getLootHiscoresHandler,
    IQueryHandler<GetPublicDeathHiscoresQuery, GetPublicDeathHiscoresResponse> getDeathHiscoresHandler,
    IQueryHandler<GetPublicClogHiscoresQuery, GetPublicClogHiscoresResponse> getClogHiscoresHandler,
    IQueryHandler<GetItemIconQuery, GetItemIconResponse> getItemIconHandler,
    IQueryHandler<GetNpcImageQuery, GetNpcImageResponse> getNpcImageHandler) : ControllerBase
{
    /// <summary>
    /// Gets clan-wide headline stats: active member count, total clan points and members per rank.
    /// </summary>
    [HttpGet("overview")]
    public async Task<ActionResult<GetPublicOverviewResponse>> GetOverview(CancellationToken cancellationToken)
    {
        var result = await getOverviewHandler.Handle(new GetPublicOverviewQuery(), cancellationToken);

        if (!result.Success)
            return BadRequest(result.Error);

        return Ok(result.Value);
    }

    /// <summary>
    /// Gets the point-based rank ladder, ascending by points required.
    /// </summary>
    [HttpGet("ranks")]
    public async Task<ActionResult<GetPublicRanksResponse>> GetRanks(CancellationToken cancellationToken)
    {
        var result = await getRanksHandler.Handle(new GetPublicRanksQuery(), cancellationToken);

        if (!result.Success)
            return BadRequest(result.Error);

        return Ok(result.Value);
    }

    /// <summary>
    /// Gets the latest big drops (item stacks worth 1M gp or more in total): RSN, rank, item, quantity, value, source and time. No member ids.
    /// </summary>
    [HttpGet("big-drops")]
    public async Task<ActionResult<GetPublicBigDropsResponse>> GetBigDrops(CancellationToken cancellationToken)
    {
        var result = await getBigDropsHandler.Handle(new GetPublicBigDropsQuery(), cancellationToken);

        if (!result.Success)
            return BadRequest(result.Error);

        return Ok(result.Value);
    }

    /// <summary>Gets this calendar month's (UTC) best single drop per member, top three. No member ids.</summary>
    [HttpGet("loot-hiscores")]
    public async Task<ActionResult<GetPublicLootHiscoresResponse>> GetLootHiscores(CancellationToken cancellationToken)
    {
        var result = await getLootHiscoresHandler.Handle(new GetPublicLootHiscoresQuery(), cancellationToken);

        if (!result.Success)
            return BadRequest(result.Error);

        return Ok(result.Value);
    }

    /// <summary>Gets this calendar month's (UTC) top five members by deaths, each with their most frequent killer. No member ids.</summary>
    [HttpGet("death-hiscores")]
    public async Task<ActionResult<GetPublicDeathHiscoresResponse>> GetDeathHiscores(CancellationToken cancellationToken)
    {
        var result = await getDeathHiscoresHandler.Handle(new GetPublicDeathHiscoresQuery(), cancellationToken);

        if (!result.Success)
            return BadRequest(result.Error);

        return Ok(result.Value);
    }

    /// <summary>Gets this calendar month's (UTC) rarest collection log item per member, top three. No member ids.</summary>
    [HttpGet("clog-hiscores")]
    public async Task<ActionResult<GetPublicClogHiscoresResponse>> GetClogHiscores(CancellationToken cancellationToken)
    {
        var result = await getClogHiscoresHandler.Handle(new GetPublicClogHiscoresQuery(), cancellationToken);

        if (!result.Success)
            return BadRequest(result.Error);

        return Ok(result.Value);
    }

    /// <summary>Gets a stored NPC image (PNG) by key (its lower-cased name), or 404 when none is stored.</summary>
    [HttpGet("npcs/{key}/image")]
    [ResponseCache(Duration = 86400)]
    public async Task<IActionResult> GetNpcImage(string key, CancellationToken cancellationToken)
    {
        var result = await getNpcImageHandler.Handle(new GetNpcImageQuery(key), cancellationToken);

        if (!result.Success)
            return NotFound();

        return File(result.Value!.Content, result.Value.ContentType);
    }

    /// <summary>Gets a stored item icon (PNG) by item id, or 404 when none is stored.</summary>
    [HttpGet("items/{itemId:int}/icon")]
    [ResponseCache(Duration = 86400)]
    public async Task<IActionResult> GetItemIcon(int itemId, CancellationToken cancellationToken)
    {
        var result = await getItemIconHandler.Handle(new GetItemIconQuery(itemId), cancellationToken);

        if (!result.Success)
            return NotFound();

        return File(result.Value!.Content, result.Value.ContentType);
    }
}
