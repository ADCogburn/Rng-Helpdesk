using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Common.Ranks;
using RngHelpdesk.Contracts.Common.Ranks.Commands;
using RngHelpdesk.Infrastructure.Users;
using RngHelpdesk.Operations.Common;

namespace RngHelpdesk.Operations.Admin;

public sealed class SetPointRankIconHandler(
    IRankThresholdProvider rankThresholdProvider,
    IRankThresholdRepository rankThresholdRepository,
    IRankReloader rankReloader,
    IUserSummaryReadStore userSummaryReadStore) : ICommandHandler<SetPointRankIconCommand>
{
    public async Task<CommandResult> Handle(SetPointRankIconCommand command, CancellationToken cancellationToken = default)
    {
        if (!await PointRankRules.IsOwnerLevelAsync(userSummaryReadStore, command.ActingUserId, cancellationToken))
            return CommandResult.Fail(PointRankRules.OwnerOnlyError);

        var icon = string.IsNullOrWhiteSpace(command.Icon) ? null : command.Icon.Trim();

        if (icon is not null && !RankIcons.IsValid(icon))
            return CommandResult.Fail($"'{icon}' is not an available rank icon.");

        var thresholds = await rankThresholdProvider.GetThresholdsAsync(cancellationToken);

        if (!thresholds.Any(t => !t.IsStaff && t.Rank.Id == command.Id))
            return CommandResult.NotFound($"Point rank {command.Id} does not exist.");

        return await CommandHandler.ExecuteAsync(async () =>
        {
            await rankThresholdRepository.SetPointRankIconAsync(command.Id, icon, cancellationToken);
            await rankReloader.ReloadAsync(cancellationToken);
        });
    }
}
