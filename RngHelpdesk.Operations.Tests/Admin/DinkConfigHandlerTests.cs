using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Security;
using RngHelpdesk.Contracts.Dink;
using RngHelpdesk.Domain.Users;
using RngHelpdesk.Infrastructure.Persistence.Dink;
using RngHelpdesk.Operations.Dink;

namespace RngHelpdesk.Operations.Tests.Admin;

public class DinkConfigHandlerTests
{
    private readonly OperationsTestFixture _fixture = new();
    private readonly InMemoryDinkConfigStore _store = new();

    private SaveDinkConfigHandler SaveHandler() => new(_store, _fixture.UserSummaryProjection);

    private async Task<ulong> CreateStaffAsync(ulong id, AppRole role)
    {
        var user = await _fixture.CreateAndDispatchUserAsync(TestUsers.DefaultActingUserId, new DiscordAccount(id, $"discord{id}"));
        _fixture.EventDispatcher.Dispatch(await _fixture.UserRoleService.ChangeRoleAsync(id, id, AppRole.Member, role));
        return user.Id;
    }

    [Fact]
    public async Task Get_NothingSaved_ReturnsEmptyObject()
    {
        var result = await new GetDinkConfigHandler(_store).Handle(new GetDinkConfigQuery());

        Assert.True(result.Success);
        Assert.Equal("{}", result.Value!.Json);
    }

    [Theory]
    [InlineData(AppRole.Owner)]
    [InlineData(AppRole.SiteAdministrator)]
    public async Task Save_OwnerLevelActor_StoresConfig(AppRole role)
    {
        var actor = await CreateStaffAsync(1, role);

        var result = await SaveHandler().Handle(new SaveDinkConfigCommand("""{"a":1}""", actor));

        Assert.True(result.Success);
        var stored = await new GetDinkConfigHandler(_store).Handle(new GetDinkConfigQuery());
        Assert.Equal("""{"a":1}""", stored.Value!.Json);
    }

    [Theory]
    [InlineData(AppRole.Administrator)]
    [InlineData(AppRole.Onyx)]
    [InlineData(AppRole.Zenyte)]
    [InlineData(AppRole.DeputyOwner)]
    [InlineData(AppRole.Member)]
    public async Task Save_ActorBelowOwner_IsRefused(AppRole role)
    {
        var actor = await CreateStaffAsync(1, role);

        var result = await SaveHandler().Handle(new SaveDinkConfigCommand("{}", actor));

        Assert.Equal(ResultStatus.Failure, result.Status);
        Assert.Null(await _store.GetAsync());
    }

    [Fact]
    public async Task Save_UnknownActor_IsRefused()
    {
        var result = await SaveHandler().Handle(new SaveDinkConfigCommand("{}", 999));

        Assert.Equal(ResultStatus.Failure, result.Status);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("{not json")]
    [InlineData("""{"a":""")]
    public async Task Save_InvalidJson_IsRejectedAndKeepsPreviousConfig(string json)
    {
        var actor = await CreateStaffAsync(1, AppRole.Owner);
        await SaveHandler().Handle(new SaveDinkConfigCommand("""{"keep":true}""", actor));

        var result = await SaveHandler().Handle(new SaveDinkConfigCommand(json, actor));

        Assert.Equal(ResultStatus.Failure, result.Status);
        Assert.Equal("""{"keep":true}""", await _store.GetAsync());
    }

    [Fact]
    public async Task Save_TooLong_IsRejected()
    {
        var actor = await CreateStaffAsync(1, AppRole.Owner);
        var json = "\"" + new string('x', SaveDinkConfigHandler.MaxLength) + "\"";

        var result = await SaveHandler().Handle(new SaveDinkConfigCommand(json, actor));

        Assert.Equal(ResultStatus.Failure, result.Status);
    }
}
