using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Dink;
using RngHelpdesk.Infrastructure.Users;
using RngHelpdesk.Operations.Common;

namespace RngHelpdesk.Operations.Dink;

public sealed class SetDinkTypeRouteHandler(IDinkRoutingStore store, IUserSummaryReadStore users)
    : ICommandHandler<SetDinkTypeRouteCommand>
{
    public async Task<CommandResult> Handle(SetDinkTypeRouteCommand command, CancellationToken cancellationToken = default)
    {
        if (!await DinkOwnerCheck.IsOwnerLevelAsync(users, command.ActingUserId, cancellationToken))
            return CommandResult.Fail(DinkOwnerCheck.OwnerOnlyError);

        var type = DinkTypeName.Normalize(command.Type);

        if (type is null)
            return CommandResult.Fail("The type must be 1 to 50 letters, digits or underscores.");

        if (command.ChannelId is { } channelId)
        {
            var routing = await store.GetAsync(cancellationToken);

            if (routing.Channels.All(c => c.Id != channelId))
                return CommandResult.Fail("Channel not found.");
        }

        return await CommandHandler.ExecuteAsync(
            () => store.SetTypeRouteAsync(type, command.ChannelId, cancellationToken));
    }
}

public sealed class RemoveDinkTypeRouteHandler(IDinkRoutingStore store, IUserSummaryReadStore users)
    : ICommandHandler<RemoveDinkTypeRouteCommand>
{
    public async Task<CommandResult> Handle(RemoveDinkTypeRouteCommand command, CancellationToken cancellationToken = default)
    {
        if (!await DinkOwnerCheck.IsOwnerLevelAsync(users, command.ActingUserId, cancellationToken))
            return CommandResult.Fail(DinkOwnerCheck.OwnerOnlyError);

        var type = DinkTypeName.Normalize(command.Type);

        if (type is null)
            return CommandResult.Fail("The type must be 1 to 50 letters, digits or underscores.");

        return await CommandHandler.ExecuteAsync(() => store.RemoveTypeRouteAsync(type, cancellationToken));
    }
}
