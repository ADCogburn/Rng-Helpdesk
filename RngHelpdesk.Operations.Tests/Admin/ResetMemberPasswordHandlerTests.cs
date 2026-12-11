using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Security;
using RngHelpdesk.Domain.Users;
using RngHelpdesk.Operations.Admin;

namespace RngHelpdesk.Operations.Tests.Admin;

public class ResetMemberPasswordHandlerTests
{
    private const string Password = "correct-password";

    private readonly OperationsTestFixture _fixture = new();

    private ResetMemberPasswordHandler CreateHandler()
        => new(_fixture.CredentialStore, _fixture.UserSummaryProjection);

    /// <summary>Creates a member with the given rank and sign-in name (password <see cref="Password"/>).</summary>
    private async Task<ulong> CreateMemberAsync(ulong id, AppRole role, string signInName)
    {
        var user = await _fixture.CreateAndDispatchUserAsync(TestUsers.DefaultActingUserId, new DiscordAccount(id, $"discord{id}"));

        if (role != AppRole.Member)
            _fixture.EventDispatcher.Dispatch(await _fixture.UserRoleService.ChangeRoleAsync(id, id, AppRole.Member, role));

        await _fixture.CredentialStore.SeedCredentialsAsync(user.Id, signInName, Password);
        return user.Id;
    }

    [Theory]
    [InlineData(AppRole.Administrator, AppRole.Member)]
    [InlineData(AppRole.SuperAdministrator, AppRole.Administrator)]
    [InlineData(AppRole.Owner, AppRole.SuperAdministrator)]
    public async Task TargetRankedBelowActor_ReplacesPasswordWithATemporaryOne(AppRole actorRole, AppRole targetRole)
    {
        var actor = await CreateMemberAsync(100, actorRole, "staff");
        var target = await CreateMemberAsync(101, targetRole, "target");

        var result = await CreateHandler().Handle(new ResetMemberPasswordCommand(actor, target));

        Assert.Equal(ResultStatus.Success, result.Status);
        Assert.Null(await _fixture.CredentialStore.ValidateCredentialsAsync("target", Password));
        var authenticated = await _fixture.CredentialStore.ValidateCredentialsAsync("target", result.Value!.TemporaryPassword);
        Assert.NotNull(authenticated);
        Assert.True(authenticated!.MustChangePassword);
        Assert.Equal("target", await _fixture.CredentialStore.GetSignInNameAsync(target));
    }

    [Theory]
    [InlineData(AppRole.Administrator, AppRole.Administrator)]
    [InlineData(AppRole.Administrator, AppRole.Owner)]
    [InlineData(AppRole.SuperAdministrator, AppRole.Owner)]
    public async Task TargetNotRankedBelowActor_FailsAndKeepsPassword(AppRole actorRole, AppRole targetRole)
    {
        var actor = await CreateMemberAsync(100, actorRole, "staff");
        var target = await CreateMemberAsync(101, targetRole, "target");

        var result = await CreateHandler().Handle(new ResetMemberPasswordCommand(actor, target));

        Assert.Equal(ResultStatus.Failure, result.Status);
        Assert.Equal(ResetMemberPasswordHandler.RankMessage, result.Error);
        Assert.NotNull(await _fixture.CredentialStore.ValidateCredentialsAsync("target", Password));
    }

    [Fact]
    public async Task Themselves_Fails()
    {
        var actor = await CreateMemberAsync(100, AppRole.Owner, "staff");

        var result = await CreateHandler().Handle(new ResetMemberPasswordCommand(actor, actor));

        Assert.Equal(ResultStatus.Failure, result.Status);
        Assert.NotNull(await _fixture.CredentialStore.ValidateCredentialsAsync("staff", Password));
    }

    [Fact]
    public async Task UnknownTarget_ReturnsNotFound()
    {
        var actor = await CreateMemberAsync(100, AppRole.Owner, "staff");

        var result = await CreateHandler().Handle(new ResetMemberPasswordCommand(actor, 999));

        Assert.Equal(ResultStatus.NotFound, result.Status);
    }

    [Fact]
    public async Task TargetWithoutCredentials_ReturnsNotFound()
    {
        var actor = await CreateMemberAsync(100, AppRole.Owner, "staff");
        var target = await _fixture.CreateAndDispatchUserAsync(TestUsers.DefaultActingUserId, new DiscordAccount(101, "discord101"));

        var result = await CreateHandler().Handle(new ResetMemberPasswordCommand(actor, target.Id));

        Assert.Equal(ResultStatus.NotFound, result.Status);
    }
}
