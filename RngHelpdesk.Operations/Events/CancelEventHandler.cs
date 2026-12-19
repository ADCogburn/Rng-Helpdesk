using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Events;
using RngHelpdesk.Infrastructure.Users;
using RngHelpdesk.Operations.Common;

namespace RngHelpdesk.Operations.Events;

/// <summary>Cancels an event that has not completed. No points are awarded. Any staff role.</summary>
public sealed class CancelEventHandler(IClanEventStore store, IUserSummaryReadStore users) : ICommandHandler<CancelEventCommand>
{
    public async Task<CommandResult> Handle(CancelEventCommand command, CancellationToken cancellationToken = default)
    {
        if (!await EventStaffCheck.IsStaffAsync(users, command.ActingUserId, cancellationToken))
            return CommandResult.Fail(EventStaffCheck.StaffOnlyError);

        return await CommandHandler.ExecuteAsync(async () =>
        {
            var existing = await store.GetAsync(command.EventId, cancellationToken)
                ?? throw new Domain.Common.AggregateNotFoundException("Event", (ulong)command.EventId);
            existing.Cancel();
            await store.SaveAsync(existing, cancellationToken);
        });
    }
}
