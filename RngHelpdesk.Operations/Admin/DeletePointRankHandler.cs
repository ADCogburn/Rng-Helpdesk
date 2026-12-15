using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Common.Ranks;
using RngHelpdesk.Contracts.Common.Ranks.Commands;
using RngHelpdesk.Infrastructure.Users;
using RngHelpdesk.Operations.Common;

namespace RngHelpdesk.Operations.Admin;

public sealed class DeletePointRankHandler(
    IRankThresholdProvider rankThresholdProvider,
    IRankThresholdRepository rankThresholdRepository,
    IRankReloader rankReloader,
    IUserSummaryReadStore userSummaryReadStore) : ICommandHandler<DeletePointRankCommand>
{
    public async Task<CommandResult> Handle(DeletePointRankCommand command, CancellationToken cancellationToken = default)
    {
        if (!await PointRankRules.IsOwnerLevelAsync(userSummaryReadStore, command.ActingUserId, cancellationToken))
            return CommandResult.Fail(PointRankRules.OwnerOnlyError);

        var thresholds = await rankThresholdProvider.GetThresholdsAsync(cancellationToken);

        var target = thresholds.FirstOrDefault(t => !t.IsStaff && t.Rank.Id == command.Id);

        if (target is null)
            return CommandResult.NotFound($"Point rank {command.Id} does not exist.");

        // The lowest point rank sits at 0, so it is what every member falls back to.
        if (thresholds.Where(t => !t.IsStaff).MinBy(t => t.PointsRequired)!.Rank.IsSameRank(target.Rank))
            return CommandResult.Fail($"{target.Rank.Name} is the lowest rank and cannot be deleted.");

        // Ranks are derived from points, so no events change: members simply resolve to the next lower rank.
        return await CommandHandler.ExecuteAsync(async () =>
        {
            await rankThresholdRepository.DeletePointRankAsync(command.Id, cancellationToken);
            await rankReloader.ReloadAsync(cancellationToken);
        });
    }
}
