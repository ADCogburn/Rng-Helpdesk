using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Security;
using RngHelpdesk.Domain.Users;
using RngHelpdesk.Operations.Admin;
using RngHelpdesk.Operations.Security;

namespace RngHelpdesk.Operations.Tests.Security;

public class SignInNameHandlerTests
{
    private const string Password = "correct-password";

    private readonly OperationsTestFixture _fixture = new();

    private ChangeOwnSignInNameHandler CreateOwnHandler() => new(_fixture.CredentialStore);

    private ChangeMemberSignInNameHandler CreateMemberHandler()
        => new(_fixture.CredentialStore, _fixture.UserSummaryProjection);

    private GetMemberSignInNameHandler CreateGetHandler()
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

    // -- Own --

    [Fact]
    public async Task Own_CorrectPassword_ChangesNameAndKeepsPassword()
    {
        var id = await CreateMemberAsync(100, AppRole.Member, "proto");

        var result = await CreateOwnHandler().Handle(new ChangeOwnSignInNameCommand(id, Password, "  ProtoHusky "));

        Assert.Equal(ResultStatus.Success, result.Status);
        Assert.Equal("ProtoHusky", await _fixture.CredentialStore.GetSignInNameAsync(id));
        Assert.NotNull(await _fixture.CredentialStore.ValidateCredentialsAsync("protohusky", Password));
        Assert.Null(await _fixture.CredentialStore.ValidateCredentialsAsync("proto", Password));
    }

    [Fact]
    public async Task Own_WrongPassword_Fails()
    {
        var id = await CreateMemberAsync(100, AppRole.Member, "proto");

        var result = await CreateOwnHandler().Handle(new ChangeOwnSignInNameCommand(id, "wrong", "ProtoHusky"));

        Assert.Equal(ResultStatus.Failure, result.Status);
        Assert.Equal("Current password is incorrect.", result.Error);
        Assert.Equal("proto", await _fixture.CredentialStore.GetSignInNameAsync(id));
    }

    [Fact]
    public async Task Own_NameHeldByAnotherMemberInAnyCase_FailsAsTaken()
    {
        await CreateMemberAsync(100, AppRole.Member, "Wa t");
        var id = await CreateMemberAsync(101, AppRole.Member, "stegas");

        var result = await CreateOwnHandler().Handle(new ChangeOwnSignInNameCommand(id, Password, "WA T"));

        Assert.Equal(ResultStatus.Failure, result.Status);
        Assert.Equal("That sign-in name is already taken.", result.Error);
    }

    [Fact]
    public async Task Own_NameDifferingOnlyInSpaces_IsNotTaken()
    {
        await CreateMemberAsync(100, AppRole.Member, "Wa t");
        var id = await CreateMemberAsync(101, AppRole.Member, "stegas");

        var result = await CreateOwnHandler().Handle(new ChangeOwnSignInNameCommand(id, Password, "Wat"));

        Assert.Equal(ResultStatus.Success, result.Status);
    }

    [Fact]
    public async Task Own_ChangingOnlyTheCaseOfTheirOwnName_Succeeds()
    {
        var id = await CreateMemberAsync(100, AppRole.Member, "proto");

        var result = await CreateOwnHandler().Handle(new ChangeOwnSignInNameCommand(id, Password, "Proto"));

        Assert.Equal(ResultStatus.Success, result.Status);
        Assert.Equal("Proto", await _fixture.CredentialStore.GetSignInNameAsync(id));
    }

    [Theory]
    [InlineData("ab")]
    [InlineData("a-name-that-is-25-chars-x")]
    [InlineData("bad!name")]
    [InlineData("   ")]
    public async Task Own_InvalidFormat_Fails(string newName)
    {
        var id = await CreateMemberAsync(100, AppRole.Member, "proto");

        var result = await CreateOwnHandler().Handle(new ChangeOwnSignInNameCommand(id, Password, newName));

        Assert.Equal(ResultStatus.Failure, result.Status);
        Assert.Equal("proto", await _fixture.CredentialStore.GetSignInNameAsync(id));
    }

    // -- Member (staff) --

    [Theory]
    [InlineData(AppRole.Administrator, AppRole.Member)]
    [InlineData(AppRole.SuperAdministrator, AppRole.Administrator)]
    [InlineData(AppRole.Owner, AppRole.SuperAdministrator)]
    public async Task Member_TargetRankedBelowActor_ChangesNameWithoutPassword(AppRole actorRole, AppRole targetRole)
    {
        var actor = await CreateMemberAsync(100, actorRole, "staff");
        var target = await CreateMemberAsync(101, targetRole, "target");

        var result = await CreateMemberHandler().Handle(new ChangeMemberSignInNameCommand(actor, target, "Renamed"));

        Assert.Equal(ResultStatus.Success, result.Status);
        Assert.Equal("Renamed", await _fixture.CredentialStore.GetSignInNameAsync(target));
        Assert.NotNull(await _fixture.CredentialStore.ValidateCredentialsAsync("Renamed", Password));
    }

    [Theory]
    [InlineData(AppRole.Administrator, AppRole.Administrator)]
    [InlineData(AppRole.Administrator, AppRole.Owner)]
    [InlineData(AppRole.SuperAdministrator, AppRole.Owner)]
    public async Task Member_TargetNotRankedBelowActor_Fails(AppRole actorRole, AppRole targetRole)
    {
        var actor = await CreateMemberAsync(100, actorRole, "staff");
        var target = await CreateMemberAsync(101, targetRole, "target");

        var result = await CreateMemberHandler().Handle(new ChangeMemberSignInNameCommand(actor, target, "Renamed"));

        Assert.Equal(ResultStatus.Failure, result.Status);
        Assert.Equal(ChangeMemberSignInNameHandler.RankMessage, result.Error);
        Assert.Equal("target", await _fixture.CredentialStore.GetSignInNameAsync(target));
    }

    [Fact]
    public async Task Member_Themselves_Fails()
    {
        var actor = await CreateMemberAsync(100, AppRole.Owner, "staff");

        var result = await CreateMemberHandler().Handle(new ChangeMemberSignInNameCommand(actor, actor, "Renamed"));

        Assert.Equal(ResultStatus.Failure, result.Status);
    }

    [Fact]
    public async Task Member_UnknownTarget_ReturnsNotFound()
    {
        var actor = await CreateMemberAsync(100, AppRole.Owner, "staff");

        var result = await CreateMemberHandler().Handle(new ChangeMemberSignInNameCommand(actor, 999, "Renamed"));

        Assert.Equal(ResultStatus.NotFound, result.Status);
    }

    // -- History --

    [Fact]
    public async Task Get_ReturnsCurrentNameAndChangesNewestFirstWithWhoChangedThem()
    {
        var actor = await CreateMemberAsync(100, AppRole.Owner, "staff");
        var target = await CreateMemberAsync(101, AppRole.Member, "first");
        await CreateMemberHandler().Handle(new ChangeMemberSignInNameCommand(actor, target, "second"));
        await CreateOwnHandler().Handle(new ChangeOwnSignInNameCommand(target, Password, "third"));

        var result = await CreateGetHandler().Handle(new GetMemberSignInNameQuery(target));

        Assert.Equal(ResultStatus.Success, result.Status);
        Assert.Equal("third", result.Value!.SignInName);
        Assert.Collection(
            result.Value.History,
            latest =>
            {
                Assert.Equal(("second", "third"), (latest.OldSignInName, latest.NewSignInName));
                Assert.Equal(target, latest.ChangedByUserId);
                Assert.Equal("discord101", latest.ChangedByName);
            },
            earliest =>
            {
                Assert.Equal(("first", "second"), (earliest.OldSignInName, earliest.NewSignInName));
                Assert.Equal(actor, earliest.ChangedByUserId);
                Assert.Equal("discord100", earliest.ChangedByName);
            });
    }

    [Fact]
    public async Task Get_UnknownMember_ReturnsNotFound()
    {
        var result = await CreateGetHandler().Handle(new GetMemberSignInNameQuery(999));

        Assert.Equal(ResultStatus.NotFound, result.Status);
    }
}
