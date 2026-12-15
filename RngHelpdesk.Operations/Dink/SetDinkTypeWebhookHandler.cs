using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Dink;
using RngHelpdesk.Infrastructure.Users;
using RngHelpdesk.Operations.Common;

namespace RngHelpdesk.Operations.Dink;

public sealed class SetDinkTypeWebhookHandler(IDinkRoutingStore store, IUserSummaryReadStore users)
    : ICommandHandler<SetDinkTypeWebhookCommand>
{
    public async Task<CommandResult> Handle(SetDinkTypeWebhookCommand command, CancellationToken cancellationToken = default)
    {
        if (!await DinkOwnerCheck.IsOwnerLevelAsync(users, command.ActingUserId, cancellationToken))
            return CommandResult.Fail(DinkOwnerCheck.OwnerOnlyError);

        var type = DinkTypes.Find(command.Type);

        if (type is null)
            return CommandResult.NotFound("Unknown Dink type.");

        var url = command.WebhookUrl?.Trim() ?? "";

        if (url.Length > 0 && !DiscordWebhookUrl.IsValid(url))
            return CommandResult.Fail("The webhook must be a https://discord.com/api/webhooks/... URL.");

        return await CommandHandler.ExecuteAsync(() => store.SetTypeAsync(type.Key, url, command.Drop, cancellationToken));
    }
}
