using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RngHelpdesk.Api.Controllers;
using RngHelpdesk.Contracts.Public;
using RngHelpdesk.Domain.Users;

namespace RngHelpdesk.Api.Tests.Controllers;

public class PublicControllerTests
{
    private readonly ApiTestFixture _fixture = new();

    private PublicController CreateController()
        => new(
            _fixture.CreateGetPublicOverviewHandler(),
            _fixture.CreateGetPublicRanksHandler(),
            _fixture.CreateGetPublicBigDropsHandler(),
            _fixture.CreateGetPublicLootHiscoresHandler(),
            _fixture.CreateGetPublicDeathHiscoresHandler(),
            _fixture.CreateGetPublicClogHiscoresHandler(),
            _fixture.CreateGetItemIconHandler(),
            _fixture.CreateGetNpcImageHandler());

    [Fact]
    public void Controller_IsAnonymousAndRoutedUnderPublic()
    {
        Assert.NotNull(Attribute.GetCustomAttribute(typeof(PublicController), typeof(AllowAnonymousAttribute)));
        Assert.NotNull(Attribute.GetCustomAttribute(typeof(PublicController), typeof(Microsoft.AspNetCore.RateLimiting.EnableRateLimitingAttribute)));
        Assert.Equal("public", ((RouteAttribute)Attribute.GetCustomAttribute(typeof(PublicController), typeof(RouteAttribute))!).Template);
    }

    [Fact]
    public async Task GetItemIcon_Unknown_ReturnsNotFound()
    {
        Assert.IsType<NotFoundResult>(await CreateController().GetItemIcon(4151, CancellationToken.None));
    }

    [Fact]
    public async Task GetItemIcon_Stored_ReturnsPng()
    {
        await _fixture.BigDrops.SaveAsync(4151, new RngHelpdesk.Contracts.Dink.ItemIcon([1, 2], "image/png"));

        var file = Assert.IsType<FileContentResult>(await CreateController().GetItemIcon(4151, CancellationToken.None));
        Assert.Equal("image/png", file.ContentType);
    }

    [Fact]
    public async Task GetBigDrops_ReturnsOk_WithNoDrops()
    {
        var ok = Assert.IsType<OkObjectResult>((await CreateController().GetBigDrops(CancellationToken.None)).Result);
        Assert.Empty(Assert.IsType<GetPublicBigDropsResponse>(ok.Value).Drops);
    }

    [Fact]
    public async Task GetOverview_ReturnsOk()
    {
        var result = await CreateController().GetOverview(CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var response = Assert.IsType<GetPublicOverviewResponse>(ok.Value);
        Assert.Equal(12, response.RankDistribution.Count);
    }

    [Fact]
    public async Task GetRanks_ReturnsOk()
    {
        var result = await CreateController().GetRanks(CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Equal(12, Assert.IsType<GetPublicRanksResponse>(ok.Value).Ranks.Count);
    }
}
