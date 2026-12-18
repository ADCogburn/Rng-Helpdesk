using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using RngHelpdesk.Api.Controllers;
using RngHelpdesk.Api.Discord;
using RngHelpdesk.Api.Tests.Controllers;
using RngHelpdesk.Contracts.Security;
using RngHelpdesk.Domain.Users;

namespace RngHelpdesk.Api.Tests.Discord;

public class MembersExportTests
{
    private sealed class FakeMessenger(params ulong[] failFor) : IDiscordDirectMessenger
    {
        public List<(ulong User, string FileName, string Csv)> Sent { get; } = [];
        public Task<bool> SendFileAsync(ulong userId, string content, string fileName, byte[] file, CancellationToken ct)
        {
            if (failFor.Contains(userId)) return Task.FromResult(false);
            Sent.Add((userId, fileName, Encoding.UTF8.GetString(file)));
            return Task.FromResult(true);
        }
    }

    private sealed class FakeRunner : IExportCommandRunner
    {
        public List<(ulong Caller, string Token)> Started { get; } = [];
        public void Start(ulong callerId, string interactionToken) => Started.Add((callerId, interactionToken));
    }

    private static async Task MakeRole(ApiTestFixture f, ulong id, AppRole role) =>
        f.EventDispatcher.Dispatch(await f.UserRoleService.ChangeRoleAsync(id, id, AppRole.Member, role));

    private static string Csv(byte[] bytes) => Encoding.UTF8.GetString(bytes);

    [Fact]
    public async Task Csv_has_bom_columns_sorting_multiple_rsns_and_inactive_flag()
    {
        var f = new ApiTestFixture();
        await f.CreateAndDispatchUserAsync(1, TestUsers.ValidDiscordAccount(10), [new RunescapeAccount("One"), new RunescapeAccount("Two")]);
        var u = await f.CreateAndDispatchUserAsync(1, TestUsers.ValidDiscordAccount(11), [new RunescapeAccount("Gone")]);
        u.Deactivate(1);
        f.EventDispatcher.Dispatch(await f.UserRepository.SaveAsync(u));

        var bytes = MembersCsv.Build(await f.UserSummaryProjection.GetAllAsync());

        Assert.Equal([0xEF, 0xBB, 0xBF], bytes.Take(3).ToArray());
        var lines = Csv(bytes).TrimStart('\uFEFF').Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(MembersCsv.Header, lines[0]);
        Assert.Equal(3, lines.Length);
        var row10 = lines.Single(l => l.Contains("One; Two"));
        Assert.StartsWith("\"=\"\"10\"\"\"", row10);
        Assert.EndsWith(",0,true", row10);
        Assert.EndsWith(",0,false", lines.Single(l => l.Contains("Gone")));
    }

    [Fact]
    public async Task Csv_masks_site_administrator_escapes_and_guards_formulas()
    {
        var f = new ApiTestFixture();
        await f.CreateAndDispatchUserAsync(1, TestUsers.ValidDiscordAccount(20), [new RunescapeAccount("=cmd"), new RunescapeAccount("a,b")]);
        await MakeRole(f, 20, AppRole.SiteAdministrator);

        var text = Csv(MembersCsv.Build(await f.UserSummaryProjection.GetAllAsync()));

        Assert.Contains("\"'=cmd; a,b\"", text);
        Assert.Contains(",Administrator,", text);
        Assert.DoesNotContain("SiteAdministrator", text);
    }

    [Fact]
    public async Task Monthly_send_goes_to_active_owners_and_site_admins_only_and_survives_a_failure()
    {
        var f = new ApiTestFixture();
        foreach (ulong id in new ulong[] { 30, 31, 32, 33, 34 })
            await f.CreateAndDispatchUserAsync(1, TestUsers.ValidDiscordAccount(id));
        await MakeRole(f, 30, AppRole.Owner);
        await MakeRole(f, 31, AppRole.SiteAdministrator);
        await MakeRole(f, 32, AppRole.Administrator);
        await MakeRole(f, 33, AppRole.Owner);
        var inactive = (await f.UserRepository.GetByIdAsync(33))!;
        inactive.Deactivate(1);
        f.EventDispatcher.Dispatch(await f.UserRepository.SaveAsync(inactive));
        var messenger = new FakeMessenger(failFor: 30);

        var result = await new MembersExportService(f.UserSummaryProjection, messenger, TimeProvider.System).SendToOwnersAsync(default);

        Assert.Equal((1, 1), result);
        Assert.Equal(31UL, Assert.Single(messenger.Sent).User);
        Assert.Matches(@"^rnghelpdesk-members-\d{4}-\d{2}-\d{2}\.csv$", messenger.Sent[0].FileName);
    }

    private static (ExportController Controller, FakeMessenger Messenger) Monthly(ApiTestFixture f, string configuredKey, string? supplied, bool discord = true)
    {
        var messenger = new FakeMessenger();
        var controller = new ExportController(
            Options.Create(new ExportOptions { TriggerKey = configuredKey }),
            Options.Create(discord ? new DiscordOptions { PublicKey = "a", ApplicationId = "1", BotToken = "t" } : new DiscordOptions()),
            new MembersExportService(f.UserSummaryProjection, messenger, TimeProvider.System));
        var http = new Microsoft.AspNetCore.Http.DefaultHttpContext();
        if (supplied is not null) http.Request.Headers["X-Export-Key"] = supplied;
        controller.ControllerContext = new ControllerContext { HttpContext = http };
        return (controller, messenger);
    }

    [Fact]
    public async Task Monthly_endpoint_accepts_the_right_key()
    {
        var f = new ApiTestFixture();
        await f.CreateAndDispatchUserAsync(1, TestUsers.ValidDiscordAccount(40));
        await MakeRole(f, 40, AppRole.Owner);
        var (controller, messenger) = Monthly(f, "secret", "secret");

        Assert.IsType<OkObjectResult>(await controller.Monthly(default));
        Assert.Single(messenger.Sent);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("wrong")]
    public async Task Monthly_endpoint_rejects_a_wrong_or_missing_key(string? supplied)
    {
        var (controller, messenger) = Monthly(new ApiTestFixture(), "secret", supplied);

        Assert.IsType<UnauthorizedResult>(await controller.Monthly(default));
        Assert.Empty(messenger.Sent);
    }

    [Theory]
    [InlineData("", true)]
    [InlineData("secret", false)]
    public async Task Monthly_endpoint_is_404_when_key_or_discord_is_unset(string key, bool discord)
    {
        var (controller, _) = Monthly(new ApiTestFixture(), key, key, discord);

        Assert.IsType<NotFoundResult>(await controller.Monthly(default));
    }

    [Theory]
    [InlineData(AppRole.Member, false)]
    [InlineData(AppRole.Administrator, false)]
    [InlineData(AppRole.Owner, true)]
    [InlineData(AppRole.SiteAdministrator, true)]
    public async Task Export_command_is_deferred_only_for_owner_level_callers(AppRole role, bool allowed)
    {
        var f = new ApiTestFixture();
        await f.CreateAndDispatchUserAsync(1, TestUsers.ValidDiscordAccount(50));
        if (role != AppRole.Member) await MakeRole(f, 50, role);
        var runner = new FakeRunner();
        var handler = new DiscordInteractionHandler(f.UserSummaryProjection, DiscordCommands.All, runner);

        var response = (await handler.HandleAsync(
            """{"type":2,"token":"tok","data":{"name":"export"},"member":{"user":{"id":"50"}}}""", default))!;

        Assert.Equal(allowed, response["type"]!.GetValue<int>() == 5);
        Assert.Equal(allowed ? 1 : 0, runner.Started.Count);
        if (allowed) Assert.Equal((50UL, "tok"), runner.Started[0]);
        else Assert.Contains("Only the clan owner", response["data"]!["content"]!.GetValue<string>());
    }

    [Fact]
    public async Task Export_command_refuses_unlinked_callers()
    {
        var runner = new FakeRunner();
        var handler = new DiscordInteractionHandler(new ApiTestFixture().UserSummaryProjection, DiscordCommands.All, runner);

        var response = (await handler.HandleAsync("""{"type":2,"data":{"name":"export"},"member":{"user":{"id":"999"}}}""", default))!;

        Assert.Contains("aren't a linked", response["data"]!["content"]!.GetValue<string>());
        Assert.Empty(runner.Started);
    }
}
