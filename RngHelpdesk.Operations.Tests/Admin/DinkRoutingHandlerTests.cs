using RngHelpdesk.Contracts.Common;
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

        var ui = _fixture.UserSummaryProjection;
        var results = new[]
        {
            (await new SetDinkTypeWebhookHandler(_store, ui).Handle(new SetDinkTypeWebhookCommand("CHAT", Hook, false, actor))).Success,
            (await new SetDinkPrimaryWebhookHandler(_store, ui).Handle(new SetDinkPrimaryWebhookCommand(Hook, actor))).Success,
            (await new RotateDinkTokenHandler(_store, ui).Handle(new RotateDinkTokenCommand(actor))).Success,
            (await new GetDinkRoutingHandler(_store, ui).Handle(new GetDinkRoutingQuery(actor))).Success,
            (await new GetDinkTokenStatusHandler(_store, ui).Handle(new GetDinkTokenStatusQuery(actor))).Success,
            (await new GetDinkLogHandler(_store, ui).Handle(new GetDinkLogQuery(new DinkLogFilter(), 1, 50, actor))).Success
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
    public async Task SetWebhook_RejectsNonDiscordWebhooks(string url)
    {
        var actor = await CreateStaffAsync(1, AppRole.Owner);

        var result = await new SetDinkTypeWebhookHandler(_store, _fixture.UserSummaryProjection)
            .Handle(new SetDinkTypeWebhookCommand("CHAT", url, false, actor));

        Assert.False(result.Success);
    }

    [Fact]
    public async Task SetWebhook_NormalizesType_RejectsUnknownType_AndBlankClears()
    {
        var actor = await CreateStaffAsync(1, AppRole.Owner);
        var set = new SetDinkTypeWebhookHandler(_store, _fixture.UserSummaryProjection);

        Assert.Equal(ResultStatus.NotFound, (await set.Handle(new SetDinkTypeWebhookCommand("bogus", Hook, false, actor))).Status);

        Assert.True((await set.Handle(new SetDinkTypeWebhookCommand("chat", Hook, false, actor))).Success);
        Assert.Equal(new DinkTypeRoute(Hook, false), (await _store.GetAsync()).Types["CHAT"]);

        Assert.True((await set.Handle(new SetDinkTypeWebhookCommand("CHAT", "  ", true, actor))).Success);
        Assert.Equal(new DinkTypeRoute("", true), (await _store.GetAsync()).Types["CHAT"]);

        Assert.False((await set.Handle(new SetDinkTypeWebhookCommand("CHAT", "https://example.com/x", false, actor))).Success);
    }

    [Fact]
    public async Task SetPrimary_StoresAndClears_AndRejectsNonDiscordUrls()
    {
        var actor = await CreateStaffAsync(1, AppRole.Owner);
        var set = new SetDinkPrimaryWebhookHandler(_store, _fixture.UserSummaryProjection);

        Assert.True((await set.Handle(new SetDinkPrimaryWebhookCommand(Hook, actor))).Success);
        Assert.Equal(Hook, (await _store.GetAsync()).PrimaryWebhook);

        Assert.False((await set.Handle(new SetDinkPrimaryWebhookCommand("https://example.com/x", actor))).Success);
        Assert.Equal(Hook, (await _store.GetAsync()).PrimaryWebhook);

        Assert.True((await set.Handle(new SetDinkPrimaryWebhookCommand(" ", actor))).Success);
        Assert.Equal("", (await _store.GetAsync()).PrimaryWebhook);
    }

    [Fact]
    public async Task GetRouting_ShowsPrimary_AndEveryTypeWithMaskedOverride()
    {
        var actor = await CreateStaffAsync(1, AppRole.Owner);
        await _store.SetPrimaryAsync(Hook);
        await _store.SetTypeAsync("LOOT", Hook, false);
        await _store.SetTypeAsync("CHAT", "", true);

        var response = (await new GetDinkRoutingHandler(_store, _fixture.UserSummaryProjection)
            .Handle(new GetDinkRoutingQuery(actor))).Value!;

        Assert.True(response.Primary.HasWebhook);
        Assert.Equal("https://discord.com/api/webhooks/1/••••", response.Primary.WebhookMasked);
        Assert.Equal(DinkTypes.All.Select(t => t.Key), response.Types.Select(t => t.Type));
        var loot = response.Types.Single(t => t.Type == "LOOT");
        Assert.True(loot.HasOverride);
        Assert.Equal("https://discord.com/api/webhooks/1/••••", loot.WebhookMasked);
        Assert.DoesNotContain("abc", loot.WebhookMasked);
        Assert.True(response.Types.Single(t => t.Type == "CHAT").Drop);
        Assert.All(response.Types.Where(t => t.Type is not ("LOOT" or "CHAT")), t =>
        {
            Assert.False(t.HasOverride);
            Assert.False(t.Drop);
        });
    }

    [Fact]
    public async Task TokenStatus_ReportsExistenceAndRotationTime()
    {
        var actor = await CreateStaffAsync(1, AppRole.Owner);
        var status = new GetDinkTokenStatusHandler(_store, _fixture.UserSummaryProjection);

        Assert.False((await status.Handle(new GetDinkTokenStatusQuery(actor))).Value!.Exists);

        await new RotateDinkTokenHandler(_store, _fixture.UserSummaryProjection).Handle(new RotateDinkTokenCommand(actor));

        var after = (await status.Handle(new GetDinkTokenStatusQuery(actor))).Value!;
        Assert.True(after.Exists);
        Assert.NotNull(after.RotatedUtc);
    }

    [Fact]
    public async Task Log_IsNewestFirst_PagedAndFiltered()
    {
        var actor = await CreateStaffAsync(1, AppRole.Owner);
        var t0 = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);

        DinkRequestLogEntry Entry(int day, string type, string rsn, string outcome)
            => new(t0.AddDays(day), type, rsn, "h", outcome is "Relayed" or "Dropped", outcome, "r", null, "{}");

        foreach (var e in new[]
                 {
                     Entry(0, "LOOT", "Alice", "Relayed"), Entry(1, "DEATH", "Bob", "Relayed"),
                     Entry(2, "LOOT", "Bob", "HashMismatch"), Entry(3, "CHAT", "alice", "Dropped")
                 })
            await _store.AppendAsync(e);

        var handler = new GetDinkLogHandler(_store, _fixture.UserSummaryProjection);

        var all = (await handler.Handle(new GetDinkLogQuery(new DinkLogFilter(), 1, 2, actor))).Value!;
        Assert.Equal(4, all.Total);
        Assert.Equal(["CHAT", "LOOT"], all.Items.Select(i => i.Type));

        var page2 = (await handler.Handle(new GetDinkLogQuery(new DinkLogFilter(), 2, 2, actor))).Value!;
        Assert.Equal(["DEATH", "LOOT"], page2.Items.Select(i => i.Type));

        Assert.Equal(2, (await handler.Handle(new GetDinkLogQuery(new DinkLogFilter(Rsn: "ALICE"), 1, 50, actor))).Value!.Total);
        Assert.Equal(1, (await handler.Handle(new GetDinkLogQuery(new DinkLogFilter(Outcome: "HashMismatch"), 1, 50, actor))).Value!.Total);
        Assert.Equal(2, (await handler.Handle(new GetDinkLogQuery(new DinkLogFilter(Type: "loot"), 1, 50, actor))).Value!.Total);
        Assert.Equal(2, (await handler.Handle(new GetDinkLogQuery(new DinkLogFilter(FromUtc: t0.AddDays(1), ToUtc: t0.AddDays(2)), 1, 50, actor))).Value!.Total);
    }
}
