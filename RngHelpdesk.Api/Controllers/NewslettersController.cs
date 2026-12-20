using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RngHelpdesk.Api.Helpers;
using RngHelpdesk.Api.Security;
using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Newsletters;
using RngHelpdesk.Operations.Common;

namespace RngHelpdesk.Api.Controllers;

/// <summary>The monthly newsletter. Owner and Site Administrator only (also re-checked in the handlers).</summary>
[ApiController]
[Route("newsletters")]
[Authorize(Policy = AuthPolicies.OwnerOnly)]
public sealed class NewslettersController(
    IQueryHandler<GetNewslettersQuery, NewslettersView> listHandler,
    IQueryHandler<GetNewsletterQuery, NewsletterView> getHandler,
    ICommandHandler<SaveNewsletterCommand> saveHandler,
    ICommandHandler<PostNewsletterCommand> postHandler) : ControllerBase
{
    public sealed record SaveRequest(string Title, string Body);

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
    {
        var result = await listHandler.Handle(new GetNewslettersQuery { ActingUserId = User.GetUserId() }, cancellationToken);
        return result.Success ? Ok(result.Value) : BadRequest(result.Error);
    }

    /// <param name="month">The month's first day, <c>yyyy-MM-dd</c>.</param>
    [HttpGet("{month}")]
    public async Task<IActionResult> Get(DateOnly month, CancellationToken cancellationToken)
    {
        var result = await getHandler.Handle(new GetNewsletterQuery(User.GetUserId(), month), cancellationToken);
        return result.Status switch
        {
            ResultStatus.Success => Ok(result.Value),
            ResultStatus.NotFound => NotFound(result.Error),
            _ => BadRequest(result.Error)
        };
    }

    [HttpPut("{month}")]
    public async Task<IActionResult> Save(DateOnly month, [FromBody] SaveRequest request, CancellationToken cancellationToken) =>
        ToAction(await saveHandler.Handle(new SaveNewsletterCommand(User.GetUserId(), month, request.Title, request.Body), cancellationToken));

    [HttpPost("{month}/post")]
    public async Task<IActionResult> Post(DateOnly month, CancellationToken cancellationToken) =>
        ToAction(await postHandler.Handle(new PostNewsletterCommand(User.GetUserId(), month), cancellationToken));

    private IActionResult ToAction(CommandResult result) => result.Status switch
    {
        ResultStatus.Success => NoContent(),
        ResultStatus.NotFound => NotFound(result.Error),
        _ => BadRequest(result.Error)
    };
}
