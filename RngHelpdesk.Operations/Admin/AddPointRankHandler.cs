using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Common.Ranks;
using RngHelpdesk.Contracts.Common.Ranks.Commands;
using RngHelpdesk.Infrastructure.Users;
using RngHelpdesk.Operations.Common;

namespace RngHelpdesk.Operations.Admin;

public sealed class AddPointRankHandler(
    IRankThresholdProvider rankThresholdProvider,
    IRankThresholdRepository rankThresholdRepository,
    IRankReloader rankReloader,
    IUserSummaryReadStore userSummaryReadStore) : ICommandHandler<AddPointRankCommand, RankRef>
{
    public async Task<CommandResult<RankRef>> Handle(AddPointRankCommand command, CancellationToken cancellationToken = default)
    {
        if (!await PointRankRules.IsOwnerLevelAsync(userSummaryReadStore, command.ActingUserId, cancellationToken))
            return CommandResult<RankRef>.Fail(PointRankRules.OwnerOnlyError);

        var thresholds = await rankThresholdProvider.GetThresholdsAsync(cancellationToken);

        var nameError = PointRankRules.ValidateName(command.Name, thresholds, renaming: null);

        if (nameError is not null)
            return CommandResult<RankRef>.Fail(nameError);

        if (command.PointsRequired < 0)
            return CommandResult<RankRef>.Fail("PointsRequired cannot be negative.");

        var clash = thresholds.FirstOrDefault(t => !t.IsStaff && t.PointsRequired == command.PointsRequired);

        if (clash is not null)
            return CommandResult<RankRef>.Fail($"{clash.Rank.Name} already requires {clash.PointsRequired} points.");

        // Like UpdateRankThresholdHandler, the check and write aren't transactional; the unique indexes backstop it.
        return await CommandHandler.ExecuteAsync(async () =>
        {
            var rank = await rankThresholdRepository.AddPointRankAsync(command.Name.Trim(), command.PointsRequired, cancellationToken);
            await rankReloader.ReloadAsync(cancellationToken);

            return rank;
        });
    }
}
