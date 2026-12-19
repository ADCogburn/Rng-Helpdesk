using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Events;
using RngHelpdesk.Domain.Events;
using RngHelpdesk.Infrastructure.Users;
using RngHelpdesk.Operations.Common;

namespace RngHelpdesk.Operations.Events;

/// <summary>A member opts in to an event that has not ended. Auto-enroll events enroll everyone when they start.</summary>
public sealed class EnrollInEventHandler(IClanEventStore store, IUserSummaryReadStore users, TimeProvider clock)
    : ICommandHandler<EnrollInEventCommand>
{
    public async Task<CommandResult> Handle(EnrollInEventCommand command, CancellationToken cancellationToken = default)
    {
        var member = await users.GetByIdAsync(command.UserId, cancellationToken);

        if (member is not { IsActive: true })
            return CommandResult.Fail("Only active members can join events.");

        return await CommandHandler.ExecuteAsync(async () =>
        {
            var ev = await store.GetAsync(command.EventId, cancellationToken)
                ?? throw new Domain.Common.AggregateNotFoundException("Event", (ulong)command.EventId);

            if (ev.Status is not (EventStatus.Upcoming or EventStatus.Live))
                throw new Domain.Common.DomainException("This event is no longer open for joining.");

            await store.EnrollAsync(ev.Id, [command.UserId], clock.GetUtcNow(), cancellationToken);
        });
    }
}

/// <summary>A member leaves an event that has not ended.</summary>
public sealed class LeaveEventHandler(IClanEventStore store) : ICommandHandler<LeaveEventCommand>
{
    public async Task<CommandResult> Handle(LeaveEventCommand command, CancellationToken cancellationToken = default)
    {
        return await CommandHandler.ExecuteAsync(async () =>
        {
            var ev = await store.GetAsync(command.EventId, cancellationToken)
                ?? throw new Domain.Common.AggregateNotFoundException("Event", (ulong)command.EventId);

            if (ev.Status is not (EventStatus.Upcoming or EventStatus.Live))
                throw new Domain.Common.DomainException("This event is no longer open for leaving.");

            await store.UnenrollAsync(ev.Id, command.UserId, cancellationToken);
        });
    }
}
