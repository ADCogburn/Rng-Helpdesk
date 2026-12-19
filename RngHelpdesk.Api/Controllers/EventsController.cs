using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RngHelpdesk.Api.Helpers;
using RngHelpdesk.Api.Security;
using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Events;
using RngHelpdesk.Domain.Events;
using RngHelpdesk.Operations.Common;

namespace RngHelpdesk.Api.Controllers;

/// <summary>Clan events. Any signed-in member reads and joins; any staff role creates, edits and cancels.</summary>
[ApiController]
[Route("events")]
[Authorize]
public sealed class EventsController(
    IQueryHandler<GetEventsQuery, GetEventsResponse> listHandler,
    IQueryHandler<GetEventQuery, EventDetailView> getHandler,
    ICommandHandler<SaveEventCommand, long> saveHandler,
    ICommandHandler<CancelEventCommand> cancelHandler,
    ICommandHandler<EnrollInEventCommand> enrollHandler,
    ICommandHandler<LeaveEventCommand> leaveHandler) : ControllerBase
{
    public sealed record EventBody(
        string Name,
        string? Description,
        EventCategory Category,
        DateTimeOffset StartUtc,
        DateTimeOffset EndUtc,
        IReadOnlyList<string>? Metrics,
        long? TargetAmount,
        bool AutoEnroll = true,
        long? MinimumGain = null,
        EventPointsBody? Points = null);

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
    {
        var result = await listHandler.Handle(new GetEventsQuery(User.GetUserId()), cancellationToken);
        return result.Success ? Ok(result.Value) : BadRequest(result.Error);
    }

    [HttpGet("{id:long}")]
    public async Task<IActionResult> Get(long id, CancellationToken cancellationToken)
    {
        var result = await getHandler.Handle(new GetEventQuery(User.GetUserId(), id), cancellationToken);

        return result.Status switch
        {
            ResultStatus.Success => Ok(result.Value),
            ResultStatus.NotFound => NotFound(result.Error),
            _ => BadRequest(result.Error)
        };
    }

    [HttpPost]
    [Authorize(Policy = AuthPolicies.AdminPlus)]
    public async Task<IActionResult> Create([FromBody] EventBody body, CancellationToken cancellationToken)
    {
        var result = await saveHandler.Handle(ToCommand(body, null), cancellationToken);
        return result.Success ? Ok(new { id = result.Value }) : BadRequest(result.Error);
    }

    [HttpPut("{id:long}")]
    [Authorize(Policy = AuthPolicies.AdminPlus)]
    public async Task<IActionResult> Update(long id, [FromBody] EventBody body, CancellationToken cancellationToken)
    {
        var result = await saveHandler.Handle(ToCommand(body, id), cancellationToken);

        return result.Status switch
        {
            ResultStatus.Success => NoContent(),
            ResultStatus.NotFound => NotFound(result.Error),
            _ => BadRequest(result.Error)
        };
    }

    [HttpPost("{id:long}/cancel")]
    [Authorize(Policy = AuthPolicies.AdminPlus)]
    public async Task<IActionResult> Cancel(long id, CancellationToken cancellationToken) =>
        ToActionResult(await cancelHandler.Handle(new CancelEventCommand(User.GetUserId(), id), cancellationToken));

    [HttpPost("{id:long}/enroll")]
    public async Task<IActionResult> Enroll(long id, CancellationToken cancellationToken) =>
        ToActionResult(await enrollHandler.Handle(new EnrollInEventCommand(User.GetUserId(), id), cancellationToken));

    [HttpDelete("{id:long}/enroll")]
    public async Task<IActionResult> Leave(long id, CancellationToken cancellationToken) =>
        ToActionResult(await leaveHandler.Handle(new LeaveEventCommand(User.GetUserId(), id), cancellationToken));

    private SaveEventCommand ToCommand(EventBody b, long? id) => new(User.GetUserId(), id, b.Name, b.Description,
        b.Category, b.StartUtc, b.EndUtc, b.Metrics ?? [], b.TargetAmount, b.AutoEnroll, b.MinimumGain, b.Points);

    private IActionResult ToActionResult(CommandResult result) => result.Status switch
    {
        ResultStatus.Success => NoContent(),
        ResultStatus.NotFound => NotFound(result.Error),
        _ => BadRequest(result.Error)
    };
}
