using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RngHelpdesk.Api.Security;
using RngHelpdesk.Contracts.Security;
using RngHelpdesk.Domain.Users;
using RngHelpdesk.Api.Controllers;
using RngHelpdesk.Api.DTOs;
using RngHelpdesk.Contracts.Common.Ranks;
using RngHelpdesk.Contracts.Common.Ranks.Queries;

namespace RngHelpdesk.Api.Tests.Controllers;

public class RankThresholdsControllerTests
{
    private readonly ApiTestFixture _fixture = new();

    private RankThresholdsController CreateController()
    {
        var controller = new RankThresholdsController(
            _fixture.CreateGetRankThresholdsHandler(),
            _fixture.CreateUpdateRankThresholdHandler(),
            _fixture.CreateAddPointRankHandler(),
            _fixture.CreateRenamePointRankHandler(),
            _fixture.CreateSetPointRankIconHandler(),
            _fixture.CreateDeletePointRankHandler());

        ControllerTestHelpers.SetActingUser(controller, TestUsers.DefaultActingUserId);
        return controller;
    }

    [Fact]
    public async Task GetRankThresholds_ReturnsOkWithEveryConfiguredThreshold()
    {
        var controller = CreateController();

        var result = await controller.GetRankThresholds(CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var response = Assert.IsType<GetRankThresholdsResponse>(ok.Value);
        Assert.Equal(17, response.Thresholds.Count);
    }

    [Fact]
    public async Task UpdatePointRankThreshold_ValidUpdate_ReturnsNoContentAndPersists()
    {
        var controller = CreateController();

        var result = await controller.UpdatePointRankThreshold(3, new UpdateRankThresholdDto { PointsRequired = 60 }, CancellationToken.None);

        Assert.IsType<NoContentResult>(result);

        var thresholds = await _fixture.RankThresholdProvider.GetThresholdsAsync();
        Assert.Equal(60, thresholds.Single(t => t.Rank.Id == 3).PointsRequired);
    }

    [Fact]
    public async Task UpdatePointRankThreshold_DuplicatePoints_ReturnsBadRequestWithHandlerError()
    {
        var controller = CreateController();

        // Mithril requires 100 points.
        var result = await controller.UpdatePointRankThreshold(3, new UpdateRankThresholdDto { PointsRequired = 100 }, CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        Assert.Contains("Mithril already requires 100 points", (string)badRequest.Value!);
    }

    [Fact]
    public async Task UpdatePointRankThreshold_RankNotConfigurable_ReturnsBadRequestWithHandlerError()
    {
        var controller = CreateController();

        var result = await controller.UpdatePointRankThreshold(999, new UpdateRankThresholdDto { PointsRequired = 100 }, CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        Assert.Contains("has no configurable point threshold", (string)badRequest.Value!);
    }

    private RankThresholdsController CreateOwnerController()
    {
        var controller = CreateController();
        ControllerTestHelpers.SetActingUser(controller, OwnerId);
        return controller;
    }

    private const ulong OwnerId = 77;

    private async Task SeedOwnerAsync()
    {
        await _fixture.CreateAndDispatchUserAsync(OwnerId, new DiscordAccount(OwnerId, "owner"));
        _fixture.EventDispatcher.Dispatch(await _fixture.UserRoleService.ChangeRoleAsync(OwnerId, OwnerId, AppRole.Member, AppRole.Owner));
    }

    [Fact]
    public async Task AddPointRank_ByOwner_ReturnsOkWithTheNewRank()
    {
        await SeedOwnerAsync();

        var result = await CreateOwnerController().AddPointRank(new AddPointRankDto { Name = "Cobalt", PointsRequired = 110 }, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var rank = Assert.IsType<RankRef>(ok.Value);
        Assert.Equal("Cobalt", rank.Name);
        Assert.Contains(await _fixture.RankThresholdProvider.GetThresholdsAsync(), t => t.Rank == rank && t.PointsRequired == 110);
    }

    [Fact]
    public async Task AddPointRank_ByNonOwner_ReturnsBadRequest()
    {
        var result = await CreateController().AddPointRank(new AddPointRankDto { Name = "Cobalt", PointsRequired = 110 }, CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public async Task SetPointRankIcon_SetsAndClears_AndRejectsUnknownNamesAndIds()
    {
        await SeedOwnerAsync();
        var controller = CreateOwnerController();

        Assert.IsType<NoContentResult>(await controller.SetPointRankIcon(3, new SetPointRankIconDto { Icon = "Sword" }, CancellationToken.None));
        Assert.IsType<NoContentResult>(await controller.SetPointRankIcon(3, new SetPointRankIconDto { Icon = null }, CancellationToken.None));
        Assert.IsType<BadRequestObjectResult>(await controller.SetPointRankIcon(3, new SetPointRankIconDto { Icon = "Nope" }, CancellationToken.None));
        Assert.IsType<NotFoundObjectResult>(await controller.SetPointRankIcon(999, new SetPointRankIconDto { Icon = "Sword" }, CancellationToken.None));
    }

    [Fact]
    public async Task RenamePointRank_ReturnsNoContent_ThenNotFoundForUnknownId()
    {
        await SeedOwnerAsync();
        var controller = CreateOwnerController();

        Assert.IsType<NoContentResult>(await controller.RenamePointRank(3, new RenamePointRankDto { Name = "Steely" }, CancellationToken.None));
        Assert.IsType<NotFoundObjectResult>(await controller.RenamePointRank(999, new RenamePointRankDto { Name = "Nope" }, CancellationToken.None));
        Assert.IsType<BadRequestObjectResult>(await controller.RenamePointRank(3, new RenamePointRankDto { Name = "Iron" }, CancellationToken.None));
    }

    [Fact]
    public async Task DeletePointRank_ReturnsNoContent_BadRequestForLowest_NotFoundForUnknown()
    {
        await SeedOwnerAsync();
        var controller = CreateOwnerController();

        Assert.IsType<NoContentResult>(await controller.DeletePointRank(3, CancellationToken.None));
        Assert.IsType<BadRequestObjectResult>(await controller.DeletePointRank(1, CancellationToken.None));
        Assert.IsType<NotFoundObjectResult>(await controller.DeletePointRank(999, CancellationToken.None));
    }

    [Fact]
    public void RankThresholds_RequireTheOwnerOnlyPolicy()
    {
        var attribute = typeof(RankThresholdsController)
            .GetCustomAttributes(typeof(AuthorizeAttribute), inherit: true)
            .Cast<AuthorizeAttribute>()
            .Single();

        Assert.Equal(AuthPolicies.OwnerOnly, attribute.Policy);
    }
}
