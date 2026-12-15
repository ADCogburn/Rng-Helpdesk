using Microsoft.AspNetCore.Mvc;
using RngHelpdesk.Api.Controllers;
using RngHelpdesk.Api.DTOs;
using RngHelpdesk.Contracts.Models.Users.Dtos;
using RngHelpdesk.Contracts.Security;
using RngHelpdesk.Contracts.Users.Commands;

namespace RngHelpdesk.Api.Tests.Controllers;

public class AdminControllerTests
{
    private readonly ApiTestFixture _fixture = new();

    private AdminController CreateController()
    {
        var controller = new AdminController(
            _fixture.CreateChangeUserRoleHandler(),
            _fixture.CreateCreateUserHandler(),
            _fixture.CreateDeactivateUserHandler(),
            _fixture.CreateReactivateUserHandler(),
            _fixture.CreateChangeMemberSignInNameHandler(),
            _fixture.CreateGetMemberSignInNameHandler(),
            _fixture.CreateResetMemberPasswordHandler());

        ControllerTestHelpers.SetActingUser(controller, TestUsers.DefaultActingUserId);
        return controller;
    }

    /// <summary>Makes the acting user an Owner, who alone can change staff ranks.</summary>
    private async Task SeedActingOwnerAsync()
    {
        var owner = await _fixture.CreateAndDispatchUserAsync(
            TestUsers.DefaultActingUserId,
            new Domain.Users.DiscordAccount(TestUsers.DefaultActingUserId, "owner"));

        _fixture.EventDispatcher.Dispatch(await _fixture.UserRoleService.ChangeRoleAsync(
            owner.Id, owner.Id, AppRole.Member, AppRole.Owner));
    }

    [Fact]
    public async Task CreateUser_ValidRequest_ReturnsCreatedAtActionWithResponse()
    {
        var controller = CreateController();
        var request = new CreateUserRequest
        {
            DiscordAccount = new DiscordAccountDto { DiscordId = TestUsers.DefaultDiscordId, Username = TestUsers.DefaultDiscordUsername }
        };

        var result = await controller.CreateUser(request, CancellationToken.None);

        var created = Assert.IsType<CreatedAtActionResult>(result.Result);
        Assert.Equal(nameof(UsersController.GetUserById), created.ActionName);
        Assert.Equal("Users", created.ControllerName);
        var response = Assert.IsType<CreateUserResponse>(created.Value);
        Assert.Equal(TestUsers.DefaultDiscordId, response.UserId);
    }

    [Fact]
    public async Task CreateUser_ActingUserIdComesFromClaimsPrincipal()
    {
        var controller = CreateController();
        var request = new CreateUserRequest
        {
            DiscordAccount = new DiscordAccountDto { DiscordId = TestUsers.DefaultDiscordId, Username = TestUsers.DefaultDiscordUsername }
        };

        await controller.CreateUser(request, CancellationToken.None);

        Assert.Equal(TestUsers.DefaultActingUserId, request.ActingUserId);
    }

    [Fact]
    public async Task CreateUser_DiscordAccountMissing_ReturnsBadRequestWithHandlerError()
    {
        var controller = CreateController();
        var request = new CreateUserRequest { DiscordAccount = null! };

        var result = await controller.CreateUser(request, CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(result.Result);
        Assert.Equal("Discord account is required.", badRequest.Value);
    }

    [Fact]
    public async Task AdminUser_TargetUserExists_ReturnsNoContentAndPromotesToAdministrator()
    {
        await SeedActingOwnerAsync();
        var user = await _fixture.CreateAndDispatchUserAsync(TestUsers.DefaultActingUserId, TestUsers.ValidDiscordAccount());
        var controller = CreateController();

        var result = await controller.AdminUser(user.Id, CancellationToken.None);

        Assert.IsType<NoContentResult>(result);
        var summary = await _fixture.UserSummaryProjection.GetByIdAsync(user.Id);
        Assert.NotNull(summary);
        Assert.Equal(AppRole.Administrator, summary!.AppRole);
    }

    [Fact]
    public async Task AdminUser_TargetUserDoesNotExist_ReturnsBadRequestWithHandlerError()
    {
        await SeedActingOwnerAsync();
        var controller = CreateController();

        var result = await controller.AdminUser(999, CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal("User not found.", badRequest.Value);
    }

    [Fact]
    public async Task DeAdminUser_TargetUserExists_ReturnsNoContentAndDemotesToMember()
    {
        await SeedActingOwnerAsync();
        var user = await _fixture.CreateAndDispatchUserAsync(TestUsers.DefaultActingUserId, TestUsers.ValidDiscordAccount());
        await CreateController().AdminUser(user.Id, CancellationToken.None);
        var controller = CreateController();

        var result = await controller.DeAdminUser(user.Id, CancellationToken.None);

        Assert.IsType<NoContentResult>(result);
        var summary = await _fixture.UserSummaryProjection.GetByIdAsync(user.Id);
        Assert.NotNull(summary);
        Assert.Equal(AppRole.Member, summary!.AppRole);
    }

    [Fact]
    public async Task DeAdminUser_TargetUserDoesNotExist_ReturnsBadRequestWithHandlerError()
    {
        await SeedActingOwnerAsync();
        var controller = CreateController();

        var result = await controller.DeAdminUser(999, CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal("User not found.", badRequest.Value);
    }

    [Fact]
    public async Task DeactivateUser_TargetUserExists_ReturnsNoContentAndMarksInactive()
    {
        var user = await _fixture.CreateAndDispatchUserAsync(TestUsers.DefaultActingUserId, TestUsers.ValidDiscordAccount());
        var controller = CreateController();

        var result = await controller.DeactivateUser(user.Id, CancellationToken.None);

        Assert.IsType<NoContentResult>(result);
        var summary = await _fixture.UserSummaryProjection.GetByIdAsync(user.Id);
        Assert.NotNull(summary);
        Assert.False(summary!.IsActive);
    }

    [Fact]
    public async Task DeactivateUser_TargetUserDoesNotExist_ReturnsBadRequestWithHandlerError()
    {
        var controller = CreateController();

        var result = await controller.DeactivateUser(999, CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal("User not found.", badRequest.Value);
    }

    [Fact]
    public async Task ReactivateUser_TargetUserExists_ReturnsNoContentAndMarksActive()
    {
        var user = await _fixture.CreateAndDispatchUserAsync(TestUsers.DefaultActingUserId, TestUsers.ValidDiscordAccount());
        await CreateController().DeactivateUser(user.Id, CancellationToken.None);
        var controller = CreateController();

        var result = await controller.ReactivateUser(user.Id, CancellationToken.None);

        Assert.IsType<NoContentResult>(result);
        var summary = await _fixture.UserSummaryProjection.GetByIdAsync(user.Id);
        Assert.NotNull(summary);
        Assert.True(summary!.IsActive);
    }

    [Fact]
    public async Task ReactivateUser_TargetUserDoesNotExist_ReturnsBadRequestWithHandlerError()
    {
        var controller = CreateController();

        var result = await controller.ReactivateUser(999, CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal("User not found.", badRequest.Value);
    }

    // -- Sign-in name --

    /// <summary>Creates a member with credentials; promotes them when a staff role is given.</summary>
    private async Task<ulong> CreateMemberWithCredentialsAsync(ulong id, AppRole role, string signInName)
    {
        await _fixture.CreateAndDispatchUserAsync(TestUsers.DefaultActingUserId, TestUsers.ValidDiscordAccount(id, $"discord{id}"));

        if (role != AppRole.Member)
            _fixture.EventDispatcher.Dispatch(await _fixture.UserRoleService.ChangeRoleAsync(id, id, AppRole.Member, role));

        await _fixture.CredentialStore.SeedCredentialsAsync(id, signInName, "correct-password");
        return id;
    }

    [Fact]
    public async Task ChangeSignInName_TargetRankedBelow_ReturnsNoContentAndRecordsHistory()
    {
        await CreateMemberWithCredentialsAsync(TestUsers.DefaultActingUserId, AppRole.Administrator, "staff");
        var target = await CreateMemberWithCredentialsAsync(200, AppRole.Member, "oldname");
        var controller = CreateController();

        var result = await controller.ChangeSignInName(target, new SignInNameDto { SignInName = "NewName" }, CancellationToken.None);

        Assert.IsType<NoContentResult>(result);
        var get = await controller.GetSignInName(target, CancellationToken.None);
        var response = Assert.IsType<GetMemberSignInNameResponse>(Assert.IsType<OkObjectResult>(get.Result).Value);
        Assert.Equal("NewName", response.SignInName);
        var change = Assert.Single(response.History);
        Assert.Equal(("oldname", "NewName", TestUsers.DefaultActingUserId), (change.OldSignInName, change.NewSignInName, change.ChangedByUserId));
    }

    [Fact]
    public async Task ChangeSignInName_TargetSameRank_ReturnsBadRequest()
    {
        await CreateMemberWithCredentialsAsync(TestUsers.DefaultActingUserId, AppRole.Administrator, "staff");
        var target = await CreateMemberWithCredentialsAsync(200, AppRole.Administrator, "otherstaff");
        var controller = CreateController();

        var result = await controller.ChangeSignInName(target, new SignInNameDto { SignInName = "NewName" }, CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public async Task ChangeSignInName_UnknownMember_ReturnsNotFound()
    {
        await CreateMemberWithCredentialsAsync(TestUsers.DefaultActingUserId, AppRole.Owner, "staff");
        var controller = CreateController();

        var result = await controller.ChangeSignInName(999, new SignInNameDto { SignInName = "NewName" }, CancellationToken.None);

        Assert.IsType<NotFoundObjectResult>(result);
    }

    [Fact]
    public async Task GetSignInName_UnknownMember_ReturnsNotFound()
    {
        var controller = CreateController();

        var result = await controller.GetSignInName(999, CancellationToken.None);

        Assert.IsType<NotFoundObjectResult>(result.Result);
    }

    [Fact]
    public async Task ResetPassword_TargetRankedBelow_ReturnsTemporaryPasswordThatMustBeChanged()
    {
        await CreateMemberWithCredentialsAsync(TestUsers.DefaultActingUserId, AppRole.Administrator, "staff");
        var target = await CreateMemberWithCredentialsAsync(200, AppRole.Member, "forgetful");
        var controller = CreateController();

        var result = await controller.ResetPassword(target, CancellationToken.None);

        var response = Assert.IsType<ResetMemberPasswordResponse>(Assert.IsType<OkObjectResult>(result.Result).Value);
        var authenticated = await _fixture.CredentialStore.ValidateCredentialsAsync("forgetful", response.TemporaryPassword);
        Assert.NotNull(authenticated);
        Assert.True(authenticated!.MustChangePassword);
    }

    [Fact]
    public async Task ResetPassword_TargetSameRank_ReturnsBadRequest()
    {
        await CreateMemberWithCredentialsAsync(TestUsers.DefaultActingUserId, AppRole.Administrator, "staff");
        var target = await CreateMemberWithCredentialsAsync(200, AppRole.Administrator, "otherstaff");
        var controller = CreateController();

        var result = await controller.ResetPassword(target, CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result.Result);
        Assert.NotNull(await _fixture.CredentialStore.ValidateCredentialsAsync("otherstaff", "correct-password"));
    }

    [Fact]
    public async Task ResetPassword_UnknownMember_ReturnsNotFound()
    {
        await CreateMemberWithCredentialsAsync(TestUsers.DefaultActingUserId, AppRole.Owner, "staff");
        var controller = CreateController();

        var result = await controller.ResetPassword(999, CancellationToken.None);

        Assert.IsType<NotFoundObjectResult>(result.Result);
    }
}
