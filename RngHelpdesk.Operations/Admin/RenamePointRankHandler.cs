using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Common.Ranks;
using RngHelpdesk.Contracts.Common.Ranks.Commands;
using RngHelpdesk.Infrastructure.Users;
using RngHelpdesk.Operations.Common;

namespace RngHelpdesk.Operations.Admin;

public sealed class RenamePointRankHandler(
    IRankThresholdProvider rankThresholdProvider,
    IRankThresholdRepository rankThresholdRepository,
    IRankReloader rankReloader,
    IUserSummaryReadStore userSummaryReadStore) : ICommandHandler<RenamePointRankCommand>
{
    public async Task<CommandResult> Handle(RenamePointRankCommand command, CancellationToken cancellationToken = default)
    {
        if (!await PointRankRules.IsOwnerLevelAsync(userSummaryReadStore, command.ActingUserId, cancellationToken))
            return CommandResult.Fail(PointRankRules.OwnerOnlyError);

        var thresholds = await rankThresholdProvider.GetThresholdsAsync(cancellationToken);

        var target = thresholds.FirstOrDefault(t => !t.IsStaff && t.Rank.Id == command.Id);

        if (target is null)
            return CommandResult.NotFound($"Point rank {command.Id} does not exist.");

        var nameError = PointRankRules.ValidateName(command.Name, thresholds, renaming: target.Rank);

        if (nameError is not null)
            return CommandResult.Fail(nameError);

        return await CommandHandler.ExecuteAsync(async () =>
        {
            await rankThresholdRepository.RenamePointRankAsync(command.Id, command.Name.Trim(), cancellationToken);
            await rankReloader.ReloadAsync(cancellationToken);
        });
    }
}
