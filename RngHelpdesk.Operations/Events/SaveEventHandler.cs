using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Events;
using RngHelpdesk.Domain.Events;
using RngHelpdesk.Infrastructure.Users;
using RngHelpdesk.Operations.Common;

namespace RngHelpdesk.Operations.Events;

/// <summary>Creates an event, or replaces the editable fields of an existing one. Any staff role.</summary>
public sealed class SaveEventHandler(IClanEventStore store, IUserSummaryReadStore users, TimeProvider clock)
    : ICommandHandler<SaveEventCommand, long>
{
    public async Task<CommandResult<long>> Handle(SaveEventCommand command, CancellationToken cancellationToken = default)
    {
        if (!await EventStaffCheck.IsStaffAsync(users, command.ActingUserId, cancellationToken))
            return CommandResult<long>.Fail(EventStaffCheck.StaffOnlyError);

        return await CommandHandler.ExecuteAsync(async () =>
        {
            var now = clock.GetUtcNow();
            var points = command.Points is null
                ? null
                : new EventPoints(command.Points.Participation, command.Points.Third, command.Points.Second, command.Points.First);

            if (command.EventId is null)
            {
                var created = ClanEvent.Create(command.ActingUserId, command.Name, command.Description, command.Category,
                    command.StartUtc, command.EndUtc, command.Metrics, command.TargetAmount, command.AutoEnroll,
                    command.MinimumGain, points, now);
                return (await store.AddAsync(created, cancellationToken)).Id;
            }

            var existing = await store.GetAsync(command.EventId.Value, cancellationToken)
                ?? throw new Domain.Common.AggregateNotFoundException("Event", (ulong)command.EventId);

            if (existing.Category != command.Category)
                throw new Domain.Common.DomainException("The category of an event cannot change.");

            existing.Update(command.Name, command.Description, command.StartUtc, command.EndUtc, command.Metrics,
                command.TargetAmount, command.AutoEnroll, command.MinimumGain, points, now);
            await store.SaveAsync(existing, cancellationToken);
            return existing.Id;
        });
    }
}
