using RngHelpdesk.Contracts.Security;
using RngHelpdesk.Domain.Users;
using RngHelpdesk.Infrastructure.Common;
using RngHelpdesk.Infrastructure.Security;
using RngHelpdesk.Infrastructure.Users;
using RngHelpdesk.Operations.Services;

namespace RngHelpdesk.Operations.Admin;

public sealed record OwnerBootstrapSettings(ulong DiscordId, string Username, string Password)
{
    // Keep the password out of logs and exception messages that format this record.
    public override string ToString() => $"{nameof(OwnerBootstrapSettings)} {{ DiscordId = {DiscordId}, Username = {Username} }}";
}

/// <summary>
/// Creates the first Owner on a fresh database, where no AdminPlus user exists to call the
/// create-user endpoints. Idempotent: does nothing once a user with that id exists, so a restart
/// never resets the Owner's password.
/// </summary>
public sealed class OwnerBootstrapper(
    IUserRepository userRepository,
    IUserRoleService roleService,
    ICredentialStore credentialStore,
    IEventDispatcher eventDispatcher)
{
    /// <returns>True if the Owner was created; false if the user already existed.</returns>
    public async Task<bool> BootstrapAsync(OwnerBootstrapSettings settings, CancellationToken ct = default)
    {
        if (await userRepository.ExistsAsync(settings.DiscordId, ct))
            return false;

        // The Owner acts on their own behalf; there is no earlier user to attribute it to.
        var user = User.Create(
            actingUserId: settings.DiscordId,
            discordAccount: new DiscordAccount(settings.DiscordId, settings.Username),
            runescapeAccounts: []);

        eventDispatcher.Dispatch(await userRepository.SaveAsync(user, ct));

        var roleEvents = await roleService.ChangeRoleAsync(
            actingUserId: settings.DiscordId,
            userId: settings.DiscordId,
            oldRole: AppRole.Member,
            newRole: AppRole.Owner,
            ct);

        eventDispatcher.Dispatch(roleEvents);

        await credentialStore.SeedCredentialsAsync(
            settings.DiscordId,
            settings.Username,
            settings.Password,
            mustChangePassword: true,
            ct);

        return true;
    }
}
