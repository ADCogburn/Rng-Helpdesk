using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Security;
using RngHelpdesk.Infrastructure.Security;
using RngHelpdesk.Operations.Common;

namespace RngHelpdesk.Operations.Security;

/// <summary>
/// A member changes their own sign-in name. Re-entering the password means a borrowed or stolen
/// session can't quietly change half of the member's login.
/// </summary>
public sealed class ChangeOwnSignInNameHandler(ICredentialStore credentialStore) : ICommandHandler<ChangeOwnSignInNameCommand>
{
    public async Task<CommandResult> Handle(ChangeOwnSignInNameCommand command, CancellationToken cancellationToken = default)
    {
        if (!await credentialStore.VerifyPasswordAsync(command.UserId, command.CurrentPassword, cancellationToken))
            return CommandResult.Fail("Current password is incorrect.");

        return await SignInNameChanger.ChangeAsync(
            credentialStore,
            userId: command.UserId,
            newSignInName: command.NewSignInName,
            actingUserId: command.UserId,
            cancellationToken);
    }
}
