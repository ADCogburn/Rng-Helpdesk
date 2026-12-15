using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Security;
using RngHelpdesk.Infrastructure.Security;
using RngHelpdesk.Infrastructure.Users;
using RngHelpdesk.Operations.Common;
using RngHelpdesk.Operations.Security;

namespace RngHelpdesk.Operations.Admin;

/// <summary>
/// Staff change another member's sign-in name, without their password. Only a member ranked
/// strictly below the acting staff member can be changed this way, so staff can't change each
/// other's (or their own: that goes through the member's own, password-checked path). The
/// password is left alone.
/// </summary>
public sealed class ChangeMemberSignInNameHandler(
    ICredentialStore credentialStore,
    IUserSummaryReadStore userSummaryReadStore) : ICommandHandler<ChangeMemberSignInNameCommand>
{
    public const string RankMessage = "You can only change the sign-in name of members ranked below you.";

    public async Task<CommandResult> Handle(ChangeMemberSignInNameCommand command, CancellationToken cancellationToken = default)
    {
        var target = await userSummaryReadStore.GetByIdAsync(command.TargetUserId, cancellationToken);

        if (target is null)
            return CommandResult.NotFound("User not found.");

        var actor = await userSummaryReadStore.GetByIdAsync(command.ActingUserId, cancellationToken);

        // The Site Administrator is hidden, so to anyone else that member does not exist.
        if (actor is not null && target.AppRole == AppRole.SiteAdministrator && actor.AppRole != AppRole.SiteAdministrator)
            return CommandResult.NotFound("User not found.");

        if (actor is null || actor.AppRole.Authority() <= target.AppRole.Authority())
            return CommandResult.Fail(RankMessage);

        return await SignInNameChanger.ChangeAsync(
            credentialStore,
            userId: command.TargetUserId,
            newSignInName: command.NewSignInName,
            actingUserId: command.ActingUserId,
            cancellationToken);
    }
}
