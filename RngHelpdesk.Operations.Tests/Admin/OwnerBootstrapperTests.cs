using RngHelpdesk.Contracts.Security;
using RngHelpdesk.Operations.Admin;

namespace RngHelpdesk.Operations.Tests.Admin;

public class OwnerBootstrapperTests
{
    private const ulong OwnerDiscordId = 223456789012345678UL;

    private readonly OperationsTestFixture _fixture = new();

    private OwnerBootstrapper CreateBootstrapper()
        => new(_fixture.UserRepository, _fixture.UserRoleService, _fixture.CredentialStore, _fixture.EventDispatcher);

    private static OwnerBootstrapSettings Settings(string password = "initial-owner-password")
        => new(OwnerDiscordId, "owner", password);

    [Fact]
    public async Task BootstrapAsync_UserDoesNotExist_CreatesActiveOwner()
    {
        var created = await CreateBootstrapper().BootstrapAsync(Settings());

        Assert.True(created);
        var summary = await _fixture.UserSummaryProjection.GetByIdAsync(OwnerDiscordId);
        Assert.NotNull(summary);
        Assert.Equal(AppRole.Owner, summary.AppRole);
        Assert.True(summary.IsActive);
    }

    [Fact]
    public async Task BootstrapAsync_UserDoesNotExist_SeedsCredentialsThatMustBeChanged()
    {
        await CreateBootstrapper().BootstrapAsync(Settings());

        var authenticated = await _fixture.CredentialStore.ValidateCredentialsAsync("owner", "initial-owner-password");
        Assert.NotNull(authenticated);
        Assert.Equal(OwnerDiscordId, authenticated.UserId);
        Assert.True(authenticated.MustChangePassword);
    }

    [Fact]
    public async Task BootstrapAsync_UserAlreadyExists_LeavesUserAndCredentialsUntouched()
    {
        var bootstrapper = CreateBootstrapper();
        await bootstrapper.BootstrapAsync(Settings());
        await _fixture.CredentialStore.ChangePasswordAsync(OwnerDiscordId, "password-the-owner-chose");

        var created = await bootstrapper.BootstrapAsync(Settings("a-different-config-password"));

        Assert.False(created);
        var authenticated = await _fixture.CredentialStore.ValidateCredentialsAsync("owner", "password-the-owner-chose");
        Assert.NotNull(authenticated);
        Assert.False(authenticated.MustChangePassword);
        Assert.Null(await _fixture.CredentialStore.ValidateCredentialsAsync("owner", "a-different-config-password"));
    }
}
