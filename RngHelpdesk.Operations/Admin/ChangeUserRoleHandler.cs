using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Security;
using RngHelpdesk.Contracts.Users.Commands;
using RngHelpdesk.Infrastructure.Common;
using RngHelpdesk.Infrastructure.Users;
using RngHelpdesk.Operations.Common;
using RngHelpdesk.Operations.Services;

namespace RngHelpdesk.Operations.Admin;

public sealed class ChangeUserRoleHandler(
    IUserRoleService userRoleService,
    IUserSummaryReadStore userSummaryReadStore,
    IEventDispatcher eventDispatcher) : ICommandHandler<ChangeUserRoleCommand>
{
    public async Task<CommandResult> Handle(ChangeUserRoleCommand command, CancellationToken cancellationToken = default)
    {
        if (!Enum.IsDefined(command.NewRole))
            return CommandResult.Fail("Invalid role.");

        var actor = await userSummaryReadStore.GetByIdAsync(command.ActingUserId, cancellationToken);

        if (actor is null || !actor.AppRole.HasOwnerAccess())
            return CommandResult.Fail("Only the Owner can change staff ranks.");

        var user = await userSummaryReadStore.GetByIdAsync(command.TargetUserId, cancellationToken);

        // The Site Administrator is hidden, so to anyone but another Site Administrator that member does not exist.
        if (user is null || (user.AppRole == AppRole.SiteAdministrator && actor.AppRole != AppRole.SiteAdministrator))
            return CommandResult.Fail("User not found.");

        if (command.NewRole is AppRole.Owner)
            return CommandResult.Fail("The Owner rank can't be assigned.");

        if (command.NewRole is AppRole.SiteAdministrator && actor.AppRole != AppRole.SiteAdministrator)
            return CommandResult.Fail("Invalid role.");

        if (user.AppRole == AppRole.Owner)
            return CommandResult.Fail("The Owner's rank can't be changed.");

        if (user.AppRole == command.NewRole)
            return CommandResult.Fail("User role is already set to the requested role.");

        return await CommandHandler.ExecuteAsync(async () =>
        {
            var ev = await userRoleService.ChangeRoleAsync(command.ActingUserId, command.TargetUserId, user.AppRole, command.NewRole, cancellationToken);

            eventDispatcher.Dispatch(ev);
        });
    }
}