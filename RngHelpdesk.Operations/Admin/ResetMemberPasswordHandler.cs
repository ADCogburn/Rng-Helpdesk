using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Security;
using RngHelpdesk.Infrastructure.Security;
using RngHelpdesk.Infrastructure.Users;
using RngHelpdesk.Operations.Common;

namespace RngHelpdesk.Operations.Admin;

/// <summary>
/// Staff reset another member's password to a new temporary one, which the member must change at
/// their next sign-in. This is the way back in for a member who has forgotten their password. Only
/// a member ranked strictly below the acting staff member can be reset, so staff can't reset each
/// other's (or their own: that goes through the member's own, password-checked change). The
/// sign-in name is left alone.
/// </summary>
public sealed class ResetMemberPasswordHandler(
    ICredentialStore credentialStore,
    IUserSummaryReadStore userSummaryReadStore) : ICommandHandler<ResetMemberPasswordCommand, ResetMemberPasswordResponse>
{
    public const string RankMessage = "You can only reset the password of members ranked below you.";

    public async Task<CommandResult<ResetMemberPasswordResponse>> Handle(ResetMemberPasswordCommand command, CancellationToken cancellationToken = default)
    {
        var target = await userSummaryReadStore.GetByIdAsync(command.TargetUserId, cancellationToken);

        if (target is null)
            return CommandResult<ResetMemberPasswordResponse>.NotFound("User not found.");

        var actor = await userSummaryReadStore.GetByIdAsync(command.ActingUserId, cancellationToken);

        // The Site Administrator is hidden, so to anyone else that member does not exist.
        if (actor is not null && target.AppRole == AppRole.SiteAdministrator && actor.AppRole != AppRole.SiteAdministrator)
            return CommandResult<ResetMemberPasswordResponse>.NotFound("User not found.");

        if (actor is null || actor.AppRole.Authority() <= target.AppRole.Authority())
            return CommandResult<ResetMemberPasswordResponse>.Fail(RankMessage);

        var temporaryPassword = await credentialStore.ResetPasswordAsync(command.TargetUserId, cancellationToken);

        if (temporaryPassword is null)
            return CommandResult<ResetMemberPasswordResponse>.NotFound("This member has no sign-in credentials.");

        var signInName = await credentialStore.GetSignInNameAsync(command.TargetUserId, cancellationToken) ?? "";

        return CommandResult<ResetMemberPasswordResponse>.Ok(new ResetMemberPasswordResponse(temporaryPassword, signInName));
    }
}
