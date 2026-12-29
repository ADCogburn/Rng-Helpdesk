using System.IdentityModel.Tokens.Jwt;
using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using RngHelpdesk.Api.Controllers;
using RngHelpdesk.Api.DTOs;
using RngHelpdesk.Contracts.Security;
using RngHelpdesk.Contracts.Users.Commands;
using RngHelpdesk.Contracts.Users.Queries;
using RngHelpdesk.Domain.Users;

namespace RngHelpdesk.Api.Tests.Controllers;

public class AuthControllerTests
{
    private readonly ApiTestFixture _fixture = new();

    private AuthController CreateController()
        => new(_fixture.CredentialStore, CreateJwtConfig(), _fixture.UserSummaryProjection, _fixture.CreateChangeOwnSignInNameHandler());

    private static IConfiguration CreateJwtConfig() =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Key"] = "test-only-signing-key-at-least-32-characters-long",
                ["Jwt:Issuer"] = "RngHelpdeskTests",
                ["Jwt:Audience"] = "RngHelpdeskTests"
            })
            .Build();

    private static void SetAnonymousUser(ControllerBase controller)
    {
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity()) }
        };
    }

    [Fact]
    public async Task GetCurrentUser_ClaimMatchesExistingUser_ReturnsOkWithUser()
    {
        var user = await _fixture.CreateAndDispatchUserAsync(TestUsers.DefaultActingUserId, TestUsers.ValidDiscordAccount());
        var controller = CreateController();
        ControllerTestHelpers.SetActingUser(controller, user.Id);

        var result = await controller.GetCurrentUser(CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var response = Assert.IsType<GetUserResponse>(ok.Value);
        Assert.Equal(user.Id, response.Id);
    }

    [Fact]
    public async Task GetCurrentUser_NoNameIdentifierClaim_ReturnsUnauthorized()
    {
        var controller = CreateController();
        SetAnonymousUser(controller);

        var result = await controller.GetCurrentUser(CancellationToken.None);

        Assert.IsType<UnauthorizedResult>(result.Result);
    }

    [Fact]
    public async Task GetCurrentUser_ClaimUserNotInReadStore_ReturnsBadRequest()
    {
        var controller = CreateController();
        ControllerTestHelpers.SetActingUser(controller, userId: 999);

        var result = await controller.GetCurrentUser(CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result.Result);
    }

    [Fact]
    public void Login_IsRateLimited()
    {
        var method = typeof(AuthController).GetMethod(nameof(AuthController.Login))!;
        var limit = method.GetCustomAttribute<Microsoft.AspNetCore.RateLimiting.EnableRateLimitingAttribute>();
        Assert.Equal(RngHelpdesk.Api.Security.ApiRateLimiting.LoginPolicy, limit?.PolicyName);
    }

    [Fact]
    public async Task Login_ValidCredentials_ReturnsOkWithToken()
    {
        var user = await _fixture.CreateAndDispatchUserAsync(TestUsers.DefaultActingUserId, TestUsers.ValidDiscordAccount());
        await _fixture.CredentialStore.SeedCredentialsAsync(user.Id, "login-user", "correct-password");
        var controller = CreateController();

        var result = await controller.Login(new LoginRequest { Username = "login-user", Password = "correct-password" }, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<LoginResponse>(ok.Value);
        Assert.False(string.IsNullOrWhiteSpace(response.Token));
    }

    [Fact]
    public async Task Login_WrongPassword_ReturnsUnauthorized()
    {
        var user = await _fixture.CreateAndDispatchUserAsync(TestUsers.DefaultActingUserId, TestUsers.ValidDiscordAccount());
        await _fixture.CredentialStore.SeedCredentialsAsync(user.Id, "login-user", "correct-password");
        var controller = CreateController();

        var result = await controller.Login(new LoginRequest { Username = "login-user", Password = "wrong-password" }, CancellationToken.None);

        Assert.IsType<UnauthorizedResult>(result);
    }

    [Fact]
    public async Task Login_CredentialsValidButUserMissingFromReadStore_ReturnsBadRequest()
    {
        // Seeds credentials for a userId that was never dispatched into UserSummaryProjection,
        // mirroring an admin/read-store desync rather than a bad password.
        await _fixture.CredentialStore.SeedCredentialsAsync(userId: 999, "orphaned-user", "correct-password");
        var controller = CreateController();

        var result = await controller.Login(new LoginRequest { Username = "orphaned-user", Password = "correct-password" }, CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public async Task Login_DeactivatedUser_ReturnsForbidden()
    {
        var user = await _fixture.CreateAndDispatchUserAsync(TestUsers.DefaultActingUserId, TestUsers.ValidDiscordAccount());
        await _fixture.CredentialStore.SeedCredentialsAsync(user.Id, "login-user", "correct-password");
        await _fixture.CreateDeactivateUserHandler().Handle(new DeactivateUserRequest(TestUsers.DefaultActingUserId, user.Id));
        var controller = CreateController();

        var result = await controller.Login(new LoginRequest { Username = "login-user", Password = "correct-password" }, CancellationToken.None);

        var forbidden = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status403Forbidden, forbidden.StatusCode);
        Assert.IsType<string>(forbidden.Value);
    }

    [Fact]
    public async Task Login_TemporaryCredentials_ReportsMustChangePassword()
    {
        var user = await _fixture.CreateAndDispatchUserAsync(TestUsers.DefaultActingUserId, TestUsers.ValidDiscordAccount());
        var (username, password) = await _fixture.CredentialStore.CreateTemporaryCredentialsAsync(user.Id, "temp-user");
        var controller = CreateController();

        var result = await controller.Login(new LoginRequest { Username = username, Password = password }, CancellationToken.None);

        var response = Assert.IsType<LoginResponse>(Assert.IsType<OkObjectResult>(result).Value);
        Assert.True(response.MustChangePassword);
    }

    [Fact]
    public async Task Login_SeededCredentials_DoesNotReportMustChangePassword()
    {
        var user = await _fixture.CreateAndDispatchUserAsync(TestUsers.DefaultActingUserId, TestUsers.ValidDiscordAccount());
        await _fixture.CredentialStore.SeedCredentialsAsync(user.Id, "login-user", "correct-password");
        var controller = CreateController();

        var result = await controller.Login(new LoginRequest { Username = "login-user", Password = "correct-password" }, CancellationToken.None);

        var response = Assert.IsType<LoginResponse>(Assert.IsType<OkObjectResult>(result).Value);
        Assert.False(response.MustChangePassword);
    }

    private static void SetActingUser(ControllerBase controller, ulong userId, string? username)
    {
        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, userId.ToString()) };
        if (username is not null)
            claims.Add(new Claim(ClaimTypes.Name, username));

        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth")) }
        };
    }

    [Fact]
    public async Task ChangePassword_CorrectCurrentPassword_ReturnsNoContentAndClearsFlag()
    {
        var user = await _fixture.CreateAndDispatchUserAsync(TestUsers.DefaultActingUserId, TestUsers.ValidDiscordAccount());
        var (username, temporaryPassword) = await _fixture.CredentialStore.CreateTemporaryCredentialsAsync(user.Id, "temp-user");
        var controller = CreateController();
        SetActingUser(controller, user.Id, username);

        var result = await controller.ChangePassword(
            new ChangePasswordDto { CurrentPassword = temporaryPassword, NewPassword = "a-new-password" },
            CancellationToken.None);

        Assert.IsType<NoContentResult>(result);
        Assert.Null(await _fixture.CredentialStore.ValidateCredentialsAsync(username, temporaryPassword));
        var after = await _fixture.CredentialStore.ValidateCredentialsAsync(username, "a-new-password");
        Assert.NotNull(after);
        Assert.False(after.MustChangePassword);
    }

    [Fact]
    public async Task ChangePassword_WrongCurrentPassword_ReturnsBadRequestAndKeepsPassword()
    {
        var user = await _fixture.CreateAndDispatchUserAsync(TestUsers.DefaultActingUserId, TestUsers.ValidDiscordAccount());
        await _fixture.CredentialStore.SeedCredentialsAsync(user.Id, "login-user", "correct-password");
        var controller = CreateController();
        SetActingUser(controller, user.Id, "login-user");

        var result = await controller.ChangePassword(
            new ChangePasswordDto { CurrentPassword = "wrong-password", NewPassword = "a-new-password" },
            CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        Assert.IsType<string>(badRequest.Value);
        Assert.NotNull(await _fixture.CredentialStore.ValidateCredentialsAsync("login-user", "correct-password"));
    }

    [Fact]
    public async Task ChangePassword_MissingUserIdClaim_ReturnsUnauthorized()
    {
        var controller = CreateController();
        SetAnonymousUser(controller);

        var result = await controller.ChangePassword(
            new ChangePasswordDto { CurrentPassword = "x", NewPassword = "a-new-password" },
            CancellationToken.None);

        Assert.IsType<UnauthorizedResult>(result);
    }

    [Fact]
    public async Task ChangePassword_AfterSignInNameChanged_StillWorksWithTheSameSession()
    {
        var user = await _fixture.CreateAndDispatchUserAsync(TestUsers.DefaultActingUserId, TestUsers.ValidDiscordAccount());
        await _fixture.CredentialStore.SeedCredentialsAsync(user.Id, "login-user", "correct-password");
        var controller = CreateController();
        SetActingUser(controller, user.Id, username: "login-user");
        await controller.ChangeSignInName(new ChangeSignInNameDto { CurrentPassword = "correct-password", NewSignInName = "renamed" }, CancellationToken.None);

        var result = await controller.ChangePassword(
            new ChangePasswordDto { CurrentPassword = "correct-password", NewPassword = "a-new-password" },
            CancellationToken.None);

        Assert.IsType<NoContentResult>(result);
        Assert.NotNull(await _fixture.CredentialStore.ValidateCredentialsAsync("renamed", "a-new-password"));
    }

    // -- Token --

    [Fact]
    public async Task Login_TokenCarriesNoSignInNameClaim()
    {
        var user = await _fixture.CreateAndDispatchUserAsync(TestUsers.DefaultActingUserId, TestUsers.ValidDiscordAccount());
        await _fixture.CredentialStore.SeedCredentialsAsync(user.Id, "login-user", "correct-password");
        var controller = CreateController();

        var result = await controller.Login(new LoginRequest { Username = "login-user", Password = "correct-password" }, CancellationToken.None);

        var token = new JwtSecurityTokenHandler().ReadJwtToken(Assert.IsType<LoginResponse>(Assert.IsType<OkObjectResult>(result).Value).Token);
        Assert.DoesNotContain(token.Claims, c => c.Value == "login-user");
        Assert.Contains(token.Claims, c => c.Value == user.Id.ToString());
    }

    // -- Sign-in name --

    private async Task<(AuthController Controller, ulong UserId)> SignedInMemberAsync(ulong discordId = TestUsers.DefaultDiscordId, string signInName = "login-user")
    {
        var user = await _fixture.CreateAndDispatchUserAsync(TestUsers.DefaultActingUserId, TestUsers.ValidDiscordAccount(discordId, $"discord{discordId}"));
        await _fixture.CredentialStore.SeedCredentialsAsync(user.Id, signInName, "correct-password");
        var controller = CreateController();
        ControllerTestHelpers.SetActingUser(controller, user.Id);
        return (controller, user.Id);
    }

    [Fact]
    public async Task GetSignInName_ReturnsTheMembersOwnName()
    {
        var (controller, _) = await SignedInMemberAsync(signInName: "Proto");

        var result = await controller.GetSignInName(CancellationToken.None);

        var dto = Assert.IsType<SignInNameDto>(Assert.IsType<OkObjectResult>(result.Result).Value);
        Assert.Equal("Proto", dto.SignInName);
    }

    [Fact]
    public async Task ChangeSignInName_CorrectPassword_ReturnsNoContentAndNewNameSignsIn()
    {
        var (controller, userId) = await SignedInMemberAsync(signInName: "Proto");

        var result = await controller.ChangeSignInName(
            new ChangeSignInNameDto { CurrentPassword = "correct-password", NewSignInName = "ProtoHusky" },
            CancellationToken.None);

        Assert.IsType<NoContentResult>(result);
        var login = await CreateController().Login(new LoginRequest { Username = "protohusky", Password = "correct-password" }, CancellationToken.None);
        Assert.IsType<OkObjectResult>(login);
        Assert.Equal("ProtoHusky", await _fixture.CredentialStore.GetSignInNameAsync(userId));
    }

    [Fact]
    public async Task ChangeSignInName_WrongPassword_ReturnsBadRequest()
    {
        var (controller, _) = await SignedInMemberAsync();

        var result = await controller.ChangeSignInName(
            new ChangeSignInNameDto { CurrentPassword = "wrong-password", NewSignInName = "ProtoHusky" },
            CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public async Task ChangeSignInName_Taken_ReturnsBadRequest()
    {
        await SignedInMemberAsync(discordId: 200, signInName: "Stegas");
        var (controller, _) = await SignedInMemberAsync(discordId: 201, signInName: "Proto");

        var result = await controller.ChangeSignInName(
            new ChangeSignInNameDto { CurrentPassword = "correct-password", NewSignInName = "stegas" },
            CancellationToken.None);

        Assert.Equal("That sign-in name is already taken.", Assert.IsType<BadRequestObjectResult>(result).Value);
    }

    // -- "Changed recently" --

    [Fact]
    public async Task Login_RecentlyChangedNameWithCorrectPassword_ReturnsGoneWithoutRevealingNewName()
    {
        var (controller, _) = await SignedInMemberAsync(signInName: "Proto");
        await controller.ChangeSignInName(new ChangeSignInNameDto { CurrentPassword = "correct-password", NewSignInName = "ProtoHusky" }, CancellationToken.None);

        var result = await CreateController().Login(new LoginRequest { Username = "proto", Password = "correct-password" }, CancellationToken.None);

        var gone = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status410Gone, gone.StatusCode);
        Assert.Equal("This sign-in name has been changed recently, please try the new one.", gone.Value);
    }

    [Fact]
    public async Task Login_RecentlyChangedNameWithWrongPassword_ReturnsUnauthorized()
    {
        var (controller, _) = await SignedInMemberAsync(signInName: "Proto");
        await controller.ChangeSignInName(new ChangeSignInNameDto { CurrentPassword = "correct-password", NewSignInName = "ProtoHusky" }, CancellationToken.None);

        var result = await CreateController().Login(new LoginRequest { Username = "proto", Password = "wrong-password" }, CancellationToken.None);

        Assert.IsType<UnauthorizedResult>(result);
    }

    [Fact]
    public async Task Login_OldNameNowHeldBySomeoneElse_CurrentHolderSignsInAndPreviousHolderIsToldItChanged()
    {
        var (a, _) = await SignedInMemberAsync(discordId: 200, signInName: "Wat");
        await a.ChangeSignInName(new ChangeSignInNameDto { CurrentPassword = "correct-password", NewSignInName = "Stegas" }, CancellationToken.None);
        var (b, bId) = await SignedInMemberAsync(discordId: 201, signInName: "Other");
        await _fixture.CredentialStore.ChangePasswordAsync(bId, "b-password");
        await b.ChangeSignInName(new ChangeSignInNameDto { CurrentPassword = "b-password", NewSignInName = "Wat" }, CancellationToken.None);

        var asB = await CreateController().Login(new LoginRequest { Username = "Wat", Password = "b-password" }, CancellationToken.None);
        var asA = await CreateController().Login(new LoginRequest { Username = "Wat", Password = "correct-password" }, CancellationToken.None);

        Assert.IsType<OkObjectResult>(asB);
        Assert.Equal(StatusCodes.Status410Gone, Assert.IsType<ObjectResult>(asA).StatusCode);
    }
}
