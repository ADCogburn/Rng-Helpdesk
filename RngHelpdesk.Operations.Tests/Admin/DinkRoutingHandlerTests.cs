using RngHelpdesk.Contracts.Dink;
using RngHelpdesk.Contracts.Security;
using RngHelpdesk.Domain.Users;
using RngHelpdesk.Infrastructure.Persistence.Dink;
using RngHelpdesk.Operations.Dink;

namespace RngHelpdesk.Operations.Tests.Admin;

public class DinkRoutingHandlerTests
{
    private const string Hook = "https://discord.com/api/webhooks/1/abc";

    private readonly OperationsTestFixture _fixture = new();
    private readonly InMemoryDinkIngestStore _store = new();

    private async Task<ulong> CreateStaffAsync(ulong id, AppRole role)
    {
        var user = await _fixture.CreateAndDispatchUserAsync(TestUsers.DefaultActingUserId, new DiscordAccount(id, $"discord{id}"));
        _fixture.EventDispatcher.Dispatch(await _fixture.UserRoleService.ChangeRoleAsync(id, id, AppRole.Member, role));
        return user.Id;
    }

    [Theory]
    [InlineData(AppRole.Owner, true)]
    [InlineData(AppRole.SiteAdministrator, true)]
    [InlineData(AppRole.Administrator, false)]
    [InlineData(AppRole.DeputyOwner, false)]
    [InlineData(AppRole.Member, false)]
    public async Task EveryEdit_IsOwnerLevelOnly(AppRole role, bool allowed)
    {
        var actor = await CreateStaffAsync(1, role);

        var results = new[]
        {
            (await new SaveDinkChannelHandler(_store, _fixture.UserSummaryProjection).Handle(new SaveDinkChannelCommand(null, "Extra", Hook, actor))).Success,
            (await new SetDinkTypeRouteHandler(_store, _fixture.UserSummaryProjection).Handle(new SetDinkTypeRouteCommand("CHAT", null, actor))).Success,
            (await new RemoveDinkTypeRouteHandler(_store, _fixture.UserSummaryProjection).Handle(new RemoveDinkTypeRouteCommand("CHAT", actor))).Success,
            (await new RotateDinkTokenHandler(_store, _fixture.UserSummaryProjection).Handle(new RotateDinkTokenCommand(actor))).Success,
            (await new GetDinkRoutingHandler(_store, _fixture.UserSummaryProjection).Handle(new GetDinkRoutingQuery(actor))).Success
        };

        Assert.All(results, r => Assert.Equal(allowed, r));
    }

    [Fact]
    public async Task RotateToken_StoresOnlyHash_AndReplacesOldToken()
    {
        var actor = await CreateStaffAsync(1, AppRole.Owner);
        var handler = new RotateDinkTokenHandler(_store, _fixture.UserSummaryProjection);

        var first = (await handler.Handle(new RotateDinkTokenCommand(actor))).Value!.Token;
        var second = (await handler.Handle(new RotateDinkTokenCommand(actor))).Value!.Token;

        Assert.NotEqual(first, second);
        Assert.NotEqual(second, await _store.GetHashAsync());
        Assert.Equal(DinkTokenHash.Compute(second), await _store.GetHashAsync());
    }

    [Theory]
    [InlineData("http://discord.com/api/webhooks/1/a")]
    [InlineData("https://evil.example/api/webhooks/1/a")]
    [InlineData("https://discord.com.evil.example/api/webhooks/1/a")]
    [InlineData("https://discord.com/other")]
    [InlineData("")]
    public async Task SaveChannel_RejectsNonDiscordWebhooks(string url)
    {
        var actor = await CreateStaffAsync(1, AppRole.Owner);

        var result = await new SaveDinkChannelHandler(_store, _fixture.UserSummaryProjection)
            .Handle(new SaveDinkChannelCommand(null, "Extra", url, actor));

        Assert.False(result.Success);
    }

    [Fact]
    public async Task SaveChannel_NamesAreUniqueIgnoringCase_AndEditsKeepTheirOwnName()
    {
        var actor = await CreateStaffAsync(1, AppRole.Owner);
        var handler = new SaveDinkChannelHandler(_store, _fixture.UserSummaryProjection);

        Assert.True((await handler.Handle(new SaveDinkChannelCommand(null, "Deaths", Hook, actor))).Success);
        Assert.False((await handler.Handle(new SaveDinkChannelCommand(null, "deaths", Hook, actor))).Success);
        Assert.True((await handler.Handle(new SaveDinkChannelCommand(2, "Deaths", Hook, actor))).Success);
        Assert.False((await handler.Handle(new SaveDinkChannelCommand(99, "Other", Hook, actor))).Success);
    }

    [Fact]
    public async Task SetTypeRoute_NormalizesType_RejectsUnknownChannel_AndCanDropAndRemove()
    {
        var actor = await CreateStaffAsync(1, AppRole.Owner);
        var set = new SetDinkTypeRouteHandler(_store, _fixture.UserSummaryProjection);

        Assert.False((await set.Handle(new SetDinkTypeRouteCommand("chat", 99, actor))).Success);
        Assert.False((await set.Handle(new SetDinkTypeRouteCommand("bad type!", null, actor))).Success);

        Assert.True((await set.Handle(new SetDinkTypeRouteCommand("chat", null, actor))).Success);
        Assert.Equal(new DinkTypeRoute("CHAT", null), Assert.Single((await _store.GetAsync()).Types));

        await new RemoveDinkTypeRouteHandler(_store, _fixture.UserSummaryProjection).Handle(new RemoveDinkTypeRouteCommand("chat", actor));
        Assert.Empty((await _store.GetAsync()).Types);
    }
}
