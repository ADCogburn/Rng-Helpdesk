using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RngHelpdesk.Api.Controllers;
using RngHelpdesk.Api.Security;
using RngHelpdesk.Contracts.Security;
using RngHelpdesk.Domain.Users;
using RngHelpdesk.Infrastructure.Persistence.Dink;
using RngHelpdesk.Operations.Dink;

namespace RngHelpdesk.Api.Tests.Controllers;

public class DinkConfigControllerTests
{
    private readonly ApiTestFixture _fixture = new();
    private readonly InMemoryDinkConfigStore _store = new();

    private DinkConfigController CreateController(ulong actingUserId = TestUsers.DefaultActingUserId)
    {
        var controller = new DinkConfigController(
            new GetDinkConfigHandler(_store),
            new SaveDinkConfigHandler(_store, _fixture.UserSummaryProjection));

        ControllerTestHelpers.SetActingUser(controller, actingUserId);
        return controller;
    }

    private static void SetBody(DinkConfigController controller, string json)
        => controller.ControllerContext.HttpContext.Request.Body = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(json));

    private async Task<ulong> CreateStaffAsync(ulong id, AppRole role)
    {
        var user = await _fixture.CreateAndDispatchUserAsync(TestUsers.DefaultActingUserId, new DiscordAccount(id, $"discord{id}"));
        _fixture.EventDispatcher.Dispatch(await _fixture.UserRoleService.ChangeRoleAsync(id, id, AppRole.Member, role));
        return user.Id;
    }

    [Fact]
    public void Get_IsAnonymous_AndSaveIsOwnerOnly()
    {
        var get = typeof(DinkConfigController).GetMethod(nameof(DinkConfigController.Get))!;
        var save = typeof(DinkConfigController).GetMethod(nameof(DinkConfigController.Save))!;

        Assert.NotNull(get.GetCustomAttribute<AllowAnonymousAttribute>());
        Assert.Equal(
            ApiRateLimiting.PublicPolicy,
            get.GetCustomAttribute<Microsoft.AspNetCore.RateLimiting.EnableRateLimitingAttribute>()?.PolicyName);
        Assert.Equal(AuthPolicies.OwnerOnly, save.GetCustomAttribute<AuthorizeAttribute>()!.Policy);
        Assert.Null(typeof(DinkConfigController).GetCustomAttribute<AuthorizeAttribute>());
    }

    [Fact]
    public async Task Get_ReturnsStoredJson()
    {
        await _store.SaveAsync("""{"a":1}""", 1);

        var result = await CreateController().Get(CancellationToken.None);

        var content = Assert.IsType<ContentResult>(result);
        Assert.Equal("""{"a":1}""", content.Content);
        Assert.Equal("application/json", content.ContentType);
    }

    [Fact]
    public async Task Save_Owner_ReturnsNoContentAndPersists()
    {
        var owner = await CreateStaffAsync(1, AppRole.Owner);
        var controller = CreateController(owner);
        SetBody(controller, """{"b":2}""");

        var result = await controller.Save(CancellationToken.None);

        Assert.IsType<NoContentResult>(result);
        Assert.Equal("""{"b":2}""", await _store.GetAsync());
    }

    [Fact]
    public async Task Save_InvalidJson_ReturnsBadRequest()
    {
        var owner = await CreateStaffAsync(1, AppRole.Owner);
        var controller = CreateController(owner);
        SetBody(controller, "{oops");

        var result = await controller.Save(CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Null(await _store.GetAsync());
    }
}
