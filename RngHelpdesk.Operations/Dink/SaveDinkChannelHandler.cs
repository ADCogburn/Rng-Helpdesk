using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Dink;
using RngHelpdesk.Infrastructure.Users;
using RngHelpdesk.Operations.Common;

namespace RngHelpdesk.Operations.Dink;

public sealed class SaveDinkChannelHandler(IDinkRoutingStore store, IUserSummaryReadStore users)
    : ICommandHandler<SaveDinkChannelCommand>
{
    public const int MaxNameLength = 50;

    public async Task<CommandResult> Handle(SaveDinkChannelCommand command, CancellationToken cancellationToken = default)
    {
        if (!await DinkOwnerCheck.IsOwnerLevelAsync(users, command.ActingUserId, cancellationToken))
            return CommandResult.Fail(DinkOwnerCheck.OwnerOnlyError);

        var name = command.Name?.Trim() ?? "";

        if (name.Length == 0 || name.Length > MaxNameLength)
            return CommandResult.Fail($"The channel name must be 1 to {MaxNameLength} characters.");

        if (!DiscordWebhookUrl.IsValid(command.WebhookUrl))
            return CommandResult.Fail("The webhook must be a https://discord.com/api/webhooks/... URL.");

        var routing = await store.GetAsync(cancellationToken);

        if (routing.Channels.Any(c => c.Id != command.Id && string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase)))
            return CommandResult.Fail("A channel with that name already exists.");

        return await CommandHandler.ExecuteAsync(async () =>
        {
            if (command.Id is null)
                await store.AddChannelAsync(name, command.WebhookUrl.Trim(), cancellationToken);
            else if (!await store.UpdateChannelAsync(command.Id.Value, name, command.WebhookUrl.Trim(), cancellationToken))
                throw new KeyNotFoundException("Channel not found.");
        });
    }
}
