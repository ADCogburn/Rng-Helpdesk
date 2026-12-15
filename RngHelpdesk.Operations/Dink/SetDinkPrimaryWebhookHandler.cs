using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Dink;
using RngHelpdesk.Infrastructure.Users;
using RngHelpdesk.Operations.Common;

namespace RngHelpdesk.Operations.Dink;

public sealed class SetDinkPrimaryWebhookHandler(IDinkRoutingStore store, IUserSummaryReadStore users)
    : ICommandHandler<SetDinkPrimaryWebhookCommand>
{
    public async Task<CommandResult> Handle(SetDinkPrimaryWebhookCommand command, CancellationToken cancellationToken = default)
    {
        if (!await DinkOwnerCheck.IsOwnerLevelAsync(users, command.ActingUserId, cancellationToken))
            return CommandResult.Fail(DinkOwnerCheck.OwnerOnlyError);

        var url = command.WebhookUrl?.Trim() ?? "";

        if (url.Length > 0 && !DiscordWebhookUrl.IsValid(url))
            return CommandResult.Fail("The webhook must be a https://discord.com/api/webhooks/... URL.");

        return await CommandHandler.ExecuteAsync(() => store.SetPrimaryAsync(url, cancellationToken));
    }
}
