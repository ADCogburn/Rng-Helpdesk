using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using RngHelpdesk.Api.Helpers;
using RngHelpdesk.Api.Security;
using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Guides;
using RngHelpdesk.Operations.Common;

namespace RngHelpdesk.Api.Controllers;

/// <summary>
/// The Guides wiki, currently Owner-level only (hidden from everyone else); the handlers re-check the editing rank,
/// page locks and staff-only actions.
/// </summary>
[ApiController]
[Route("guides")]
[Authorize(Policy = AuthPolicies.OwnerOnly)]
public sealed class GuidesController(
    IQueryHandler<GetGuidesQuery, GuidesView> listHandler,
    IQueryHandler<GetGuideNamesQuery, GuideNamesView> namesHandler,
    IQueryHandler<GetGuidePageQuery, GuidePageView> pageHandler,
    IQueryHandler<GetGuideVersionsQuery, GuideVersionsView> versionsHandler,
    IQueryHandler<GetGuideVersionQuery, GuideVersionBodyView> versionHandler,
    IQueryHandler<GetGuideSettingsQuery, GuideSettingsView> settingsHandler,
    IQueryHandler<SearchGuideItemsQuery, GuideItemSearchView> itemSearchHandler,
    ICommandHandler<CreateGuidePageCommand, GuidePageView> createHandler,
    ICommandHandler<SaveGuidePageCommand, GuidePageView> saveHandler,
    ICommandHandler<RevertGuidePageCommand, GuidePageView> revertHandler,
    ICommandHandler<SetGuideLockedCommand> lockHandler,
    ICommandHandler<SetGuideArchivedCommand> archiveHandler,
    ICommandHandler<CreateGuideSectionCommand> createSectionHandler,
    ICommandHandler<RenameGuideSectionCommand> renameSectionHandler,
    ICommandHandler<ReorderGuideSectionsCommand> reorderSectionsHandler,
    ICommandHandler<DeleteGuideSectionCommand> deleteSectionHandler,
    ICommandHandler<SetGuideMinimumRankCommand> minimumRankHandler,
    ICommandHandler<SetDisplayNameCommand> displayNameHandler,
    ICommandHandler<SaveGuideItemLinkCommand> saveItemLinkHandler,
    ICommandHandler<DeleteGuideItemLinkCommand> deleteItemLinkHandler) : ControllerBase
{
    public const string ItemSearchRateLimitPolicy = "guide-item-search";

    public sealed record CreatePageRequest(string Name, PageKind Kind, int? SectionId, string Body, string? Summary);
    public sealed record SaveRequest(int BaseVersion, string Body, int? SectionId, string? Summary);
    public sealed record RevertRequest(int BaseVersion, int ToVersion);
    public sealed record NameRequest(string Name);
    public sealed record OrderRequest(List<int> SectionIds);
    public sealed record MinimumRankRequest(int RankId);
    public sealed record ItemLinkRequest(string Name, int ItemId);

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct) =>
        ToAction(await listHandler.Handle(new GetGuidesQuery(User.GetUserId()), ct));

    /// <summary>Every live page's name and kind, for <c>[[ ]]</c> suggestions and link colors.</summary>
    [HttpGet("names")]
    public async Task<IActionResult> Names(CancellationToken ct) =>
        ToAction(await namesHandler.Handle(new GetGuideNamesQuery(User.GetUserId()), ct));

    /// <summary>Searches OSRS items by name for the editor's "embed pic" button; rate limited per member.</summary>
    [HttpGet("items/search")]
    [EnableRateLimiting(ItemSearchRateLimitPolicy)]
    public async Task<IActionResult> SearchItems([FromQuery] string? q, CancellationToken ct) =>
        ToAction(await itemSearchHandler.Handle(new SearchGuideItemsQuery(User.GetUserId(), q ?? ""), ct));

    /// <summary>Teaches a name-to-icon link every editor then sees as a suggestion (editors).</summary>
    [HttpPut("items/links")]
    public async Task<IActionResult> SaveItemLink([FromBody] ItemLinkRequest r, CancellationToken ct) =>
        ToAction(await saveItemLinkHandler.Handle(new SaveGuideItemLinkCommand(User.GetUserId(), r.Name, r.ItemId), ct));

    /// <summary>Removes a taught link (staff).</summary>
    [HttpDelete("items/links")]
    public async Task<IActionResult> DeleteItemLink([FromQuery] string? name, CancellationToken ct) =>
        ToAction(await deleteItemLinkHandler.Handle(new DeleteGuideItemLinkCommand(User.GetUserId(), name ?? ""), ct));

    [HttpGet("{id:long}")]
    public async Task<IActionResult> Get(long id, CancellationToken ct) =>
        ToAction(await pageHandler.Handle(new GetGuidePageQuery(User.GetUserId(), id), ct));

    [HttpGet("{id:long}/versions")]
    public async Task<IActionResult> Versions(long id, CancellationToken ct) =>
        ToAction(await versionsHandler.Handle(new GetGuideVersionsQuery(User.GetUserId(), id), ct));

    [HttpGet("{id:long}/versions/{version:int}")]
    public async Task<IActionResult> Version(long id, int version, CancellationToken ct) =>
        ToAction(await versionHandler.Handle(new GetGuideVersionQuery(User.GetUserId(), id, version), ct));

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreatePageRequest r, CancellationToken ct) =>
        ToAction(await createHandler.Handle(new CreateGuidePageCommand(User.GetUserId(), r.Name, r.Kind, r.SectionId, r.Body, r.Summary), ct));

    /// <summary>409 when the page moved on since <c>baseVersion</c>; the body is the newer page.</summary>
    [HttpPut("{id:long}")]
    public async Task<IActionResult> Save(long id, [FromBody] SaveRequest r, CancellationToken ct) =>
        ToAction(await saveHandler.Handle(new SaveGuidePageCommand(User.GetUserId(), id, r.BaseVersion, r.Body, r.SectionId, r.Summary), ct));

    [HttpPost("{id:long}/revert")]
    public async Task<IActionResult> Revert(long id, [FromBody] RevertRequest r, CancellationToken ct) =>
        ToAction(await revertHandler.Handle(new RevertGuidePageCommand(User.GetUserId(), id, r.BaseVersion, r.ToVersion), ct));

    [HttpPost("{id:long}/lock")]
    public async Task<IActionResult> Lock(long id, CancellationToken ct) =>
        ToAction(await lockHandler.Handle(new SetGuideLockedCommand(User.GetUserId(), id, true), ct));

    [HttpPost("{id:long}/unlock")]
    public async Task<IActionResult> Unlock(long id, CancellationToken ct) =>
        ToAction(await lockHandler.Handle(new SetGuideLockedCommand(User.GetUserId(), id, false), ct));

    [HttpPost("{id:long}/archive")]
    public async Task<IActionResult> Archive(long id, CancellationToken ct) =>
        ToAction(await archiveHandler.Handle(new SetGuideArchivedCommand(User.GetUserId(), id, true), ct));

    [HttpPost("{id:long}/restore")]
    public async Task<IActionResult> Restore(long id, CancellationToken ct) =>
        ToAction(await archiveHandler.Handle(new SetGuideArchivedCommand(User.GetUserId(), id, false), ct));

    [HttpPost("sections")]
    public async Task<IActionResult> CreateSection([FromBody] NameRequest r, CancellationToken ct) =>
        ToAction(await createSectionHandler.Handle(new CreateGuideSectionCommand(User.GetUserId(), r.Name), ct));

    [HttpPut("sections/{id:int}")]
    public async Task<IActionResult> RenameSection(int id, [FromBody] NameRequest r, CancellationToken ct) =>
        ToAction(await renameSectionHandler.Handle(new RenameGuideSectionCommand(User.GetUserId(), id, r.Name), ct));

    [HttpPut("sections/order")]
    public async Task<IActionResult> ReorderSections([FromBody] OrderRequest r, CancellationToken ct) =>
        ToAction(await reorderSectionsHandler.Handle(new ReorderGuideSectionsCommand(User.GetUserId(), r.SectionIds), ct));

    [HttpDelete("sections/{id:int}")]
    public async Task<IActionResult> DeleteSection(int id, CancellationToken ct) =>
        ToAction(await deleteSectionHandler.Handle(new DeleteGuideSectionCommand(User.GetUserId(), id), ct));

    [HttpGet("settings")]
    public async Task<IActionResult> GetSettings(CancellationToken ct) =>
        ToAction(await settingsHandler.Handle(new GetGuideSettingsQuery(User.GetUserId()), ct));

    [HttpPut("settings/minimum-rank")]
    public async Task<IActionResult> SetMinimumRank([FromBody] MinimumRankRequest r, CancellationToken ct) =>
        ToAction(await minimumRankHandler.Handle(new SetGuideMinimumRankCommand(User.GetUserId(), r.RankId), ct));

    [HttpPut("display-name")]
    public async Task<IActionResult> SetDisplayName([FromBody] NameRequest r, CancellationToken ct) =>
        ToAction(await displayNameHandler.Handle(new SetDisplayNameCommand(User.GetUserId(), r.Name), ct));

    private IActionResult ToAction<T>(QueryResult<T> result) => result.Status switch
    {
        ResultStatus.Success => Ok(result.Value),
        ResultStatus.NotFound => NotFound(result.Error),
        _ => BadRequest(result.Error)
    };

    private IActionResult ToAction(CommandResult result) => result.Status switch
    {
        ResultStatus.Success => NoContent(),
        ResultStatus.NotFound => NotFound(result.Error),
        ResultStatus.Conflict => Conflict(result.Error),
        _ => BadRequest(result.Error)
    };

    private IActionResult ToAction<T>(CommandResult<T> result) => result.Status switch
    {
        ResultStatus.Success => Ok(result.Value),
        ResultStatus.NotFound => NotFound(result.Error),
        ResultStatus.Conflict => Conflict(new { error = result.Error, current = result.Value }),
        _ => BadRequest(result.Error)
    };
}
