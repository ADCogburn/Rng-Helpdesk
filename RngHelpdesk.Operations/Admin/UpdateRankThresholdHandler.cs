using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Common.Ranks;
using RngHelpdesk.Contracts.Common.Ranks.Commands;
using RngHelpdesk.Contracts.Security;
using RngHelpdesk.Infrastructure.Users;
using RngHelpdesk.Operations.Common;

namespace RngHelpdesk.Operations.Admin;

public sealed class UpdateRankThresholdHandler(
    IRankThresholdProvider rankThresholdProvider,
    IRankThresholdRepository rankThresholdRepository,
    IRankReloader rankReloader,
    IUserSummaryReadStore userSummaryReadStore) : ICommandHandler<UpdateRankThresholdCommand>
{
    public async Task<CommandResult> Handle(UpdateRankThresholdCommand command, CancellationToken cancellationToken = default)
    {
        // Known gap: the read-check-write below isn't transactional, so two concurrent updates could
        // pass the uniqueness check together; the database's unique index on point-rank points still
        // rejects the second one. This is a low-traffic admin config table, not a hot path.
        var thresholds = await rankThresholdProvider.GetThresholdsAsync(cancellationToken);

        var target = thresholds.FirstOrDefault(t => t.Rank.IsSameRank(command.Rank));

        if (target is null)
            return CommandResult.Fail($"'{command.Rank.Name}' has no configurable point threshold.");

        // Any staff member edits point-rank thresholds; only Owner-level staff edit staff-rank ones.
        if (target.IsStaff)
        {
            var actor = await userSummaryReadStore.GetByIdAsync(command.ActingUserId, cancellationToken);

            if (actor is null || !actor.AppRole.HasOwnerAccess())
                return CommandResult.Fail("Only the Owner can change the thresholds of staff ranks.");
        }
        else
        {
            // Point ranks order by points, so each threshold is unique. The lowest rank stays at 0
            // so every member matches a rank.
            if (command.PointsRequired < 0)
                return CommandResult.Fail("PointsRequired cannot be negative.");

            var lowest = thresholds.Where(t => !t.IsStaff).MinBy(t => t.PointsRequired);

            if (lowest is not null && lowest.Rank == target.Rank && command.PointsRequired != 0)
                return CommandResult.Fail($"{target.Rank.Name} is the lowest rank and must stay at 0 points.");

            var clash = thresholds.FirstOrDefault(t =>
                !t.IsStaff && t.Rank != target.Rank && t.PointsRequired == command.PointsRequired);

            if (clash is not null)
                return CommandResult.Fail($"{clash.Rank.Name} already requires {clash.PointsRequired} points.");
        }

        return await CommandHandler.ExecuteAsync(async () =>
        {
            await rankThresholdRepository.UpdatePointsRequiredAsync(command.Rank, command.PointsRequired, cancellationToken);
            await rankReloader.ReloadAsync(cancellationToken);
        });
    }
}
