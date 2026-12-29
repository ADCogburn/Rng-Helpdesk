using System.Reflection;
using RngHelpdesk.Api.Discord.Applications;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Org.BouncyCastle.Math.EC.Rfc8032;
using RngHelpdesk.Api.Controllers;
using RngHelpdesk.Api.Discord;
using RngHelpdesk.Api.Tests.Controllers;
using RngHelpdesk.Contracts.Security;
using RngHelpdesk.Domain.Users;

namespace RngHelpdesk.Api.Tests.Discord;

public class DiscordInteractionTests
{
    [Fact]
    public void Interactions_AreExemptFromRateLimiting()
    {
        Assert.NotNull(typeof(DiscordInteractionsController)
            .GetCustomAttribute<Microsoft.AspNetCore.RateLimiting.DisableRateLimitingAttribute>());
    }

    private const string Timestamp = "1700000000";
    private static readonly byte[] PrivateKey = Enumerable.Range(1, 32).Select(i => (byte)i).ToArray();
    private static readonly byte[] PublicKey = DerivePublicKey();

    private static byte[] DerivePublicKey()
    {
        var key = new byte[Ed25519.PublicKeySize];
        Ed25519.GeneratePublicKey(PrivateKey, 0, key, 0);
        return key;
    }

    private static string Sign(string timestamp, string body)
    {
        var message = Encoding.UTF8.GetBytes(timestamp + body);
        var signature = new byte[Ed25519.SignatureSize];
        Ed25519.Sign(PrivateKey, 0, message, 0, message.Length, signature, 0);
        return Convert.ToHexString(signature).ToLowerInvariant();
    }

    private static IOptions<DiscordOptions> Options(bool configured = true) => Microsoft.Extensions.Options.Options.Create(
        configured
            ? new DiscordOptions { PublicKey = Convert.ToHexString(PublicKey), ApplicationId = "1", BotToken = "t" }
            : new DiscordOptions());

    private static IReadOnlyList<DiscordCommand> TestCommands { get; } =
    [
        .. DiscordCommands.All,
        new("secret", "Owner only", OwnerOnly: true)
    ];

    private static (DiscordInteractionsController Controller, ApiTestFixture Fixture) Build(
        string body, string? signature, string? timestamp = Timestamp, bool configured = true, RecordingApi? api = null,
        bool deferred = false)
    {
        var fixture = new ApiTestFixture();
        var options = Options(configured);
        var controller = new DiscordInteractionsController(
            options,
            new Ed25519DiscordSignatureVerifier(options),
            new DiscordInteractionHandler(fixture.UserSummaryProjection, TestCommands),
            api ?? new RecordingApi(),
            Microsoft.Extensions.Logging.Abstractions.NullLogger<DiscordInteractionsController>.Instance);

        var http = new Microsoft.AspNetCore.Http.DefaultHttpContext();
        http.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(body));
        if (signature is not null) http.Request.Headers["X-Signature-Ed25519"] = signature;
        if (timestamp is not null) http.Request.Headers["X-Signature-Timestamp"] = timestamp;
        if (deferred) http.Request.Headers["X-Deferred-Interaction"] = "1";
        controller.ControllerContext = new ControllerContext { HttpContext = http };
        return (controller, fixture);
    }

    private sealed class RecordingApi : RngHelpdesk.Api.Discord.Applications.IDiscordApi
    {
        public List<(string Token, JsonObject Message)> Edits { get; } = [];
        public Task<string> PostChannelMessageAsync(string channelId, JsonObject message, CancellationToken ct) => Task.FromResult("m");
        public Task EditOriginalResponseAsync(string interactionToken, JsonObject message, CancellationToken ct)
        {
            Edits.Add((interactionToken, message));
            return Task.CompletedTask;
        }
        public Task FollowUpAsync(string interactionToken, string content, CancellationToken ct) => Task.CompletedTask;
        public Task<PostedMessage> PostChannelMessageWithFileAsync(string channelId, JsonObject message, string fileName, byte[] file, string contentType, CancellationToken ct) =>
            Task.FromResult(new PostedMessage("msg1", null));

        public Task<DownloadedImage?> DownloadImageAsync(string url, CancellationToken ct) => Task.FromResult<DownloadedImage?>(null);

        public Task<bool> TrySendDirectMessageAsync(ulong userId, string content, CancellationToken ct) => Task.FromResult(true);
    }

    private static JsonObject Json(IActionResult result) =>
        JsonNode.Parse(Assert.IsType<ContentResult>(result).Content!)!.AsObject();

    private static string Command(string name, ulong callerId) =>
        "{\"type\":2,\"data\":{\"name\":\"" + name + "\"},\"member\":{\"user\":{\"id\":\"" + callerId + "\"}}}";

    private static string Content(JsonObject response) => response["data"]!["content"]!.GetValue<string>();

    [Fact]
    public async Task Ping_with_valid_signature_gets_pong()
    {
        const string body = """{"type":1}""";
        var (controller, _) = Build(body, Sign(Timestamp, body));

        var response = Json(await controller.Post(default));

        Assert.Equal(1, response["type"]!.GetValue<int>());
    }

    [Fact]
    public async Task Invalid_signature_is_401()
    {
        const string body = """{"type":1}""";
        var (controller, _) = Build(body, Sign(Timestamp, """{"type":2}"""));

        Assert.IsType<UnauthorizedResult>(await controller.Post(default));
    }

    [Fact]
    public async Task Signature_for_another_timestamp_is_401()
    {
        const string body = """{"type":1}""";
        var (controller, _) = Build(body, Sign("1", body));

        Assert.IsType<UnauthorizedResult>(await controller.Post(default));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("not-hex")]
    [InlineData("abcd")]
    public async Task Missing_or_malformed_signature_is_401(string? signature)
    {
        var (controller, _) = Build("""{"type":1}""", signature);

        Assert.IsType<UnauthorizedResult>(await controller.Post(default));
    }

    [Fact]
    public async Task Missing_timestamp_is_401()
    {
        const string body = """{"type":1}""";
        var (controller, _) = Build(body, Sign(Timestamp, body), timestamp: null);

        Assert.IsType<UnauthorizedResult>(await controller.Post(default));
    }

    [Fact]
    public async Task Endpoint_is_404_when_not_configured()
    {
        const string body = """{"type":1}""";
        var (controller, _) = Build(body, Sign(Timestamp, body), configured: false);

        Assert.IsType<NotFoundResult>(await controller.Post(default));
    }

    private static async Task<JsonObject> Run(ApiTestFixture fixture, string body)
    {
        var handler = new DiscordInteractionHandler(fixture.UserSummaryProjection, TestCommands);
        return (await handler.HandleAsync(body, default))!;
    }

    [Fact]
    public async Task Deferred_command_edits_the_original_reply_instead_of_answering_inline()
    {
        var body = "{\"type\":2,\"token\":\"tok123\",\"data\":{\"name\":\"whoami\"},\"member\":{\"user\":{\"id\":\"510\"}}}";
        var api = new RecordingApi();
        var (controller, fixture) = Build(body, Sign(Timestamp, body), api: api, deferred: true);
        await fixture.CreateAndDispatchUserAsync(1, TestUsers.ValidDiscordAccount(510), [new RunescapeAccount("Gamma")]);

        var result = await controller.Post(default);

        Assert.IsType<NoContentResult>(result);
        var edit = Assert.Single(api.Edits);
        Assert.Equal("tok123", edit.Token);
        Assert.Contains("Gamma", edit.Message["content"]!.GetValue<string>());
        Assert.Null(edit.Message["flags"]);
    }

    [Fact]
    public async Task Whoami_replies_ephemerally_with_rsns_rank_points_and_role()
    {
        var fixture = new ApiTestFixture();
        await fixture.CreateAndDispatchUserAsync(1, TestUsers.ValidDiscordAccount(500), [new RunescapeAccount("Alpha"), new RunescapeAccount("Beta")]);

        var response = await Run(fixture, Command("whoami", 500));

        Assert.Equal(64, response["data"]!["flags"]!.GetValue<int>());
        var text = Content(response);
        Assert.Contains("Alpha, Beta", text);
        Assert.Contains("Rank:", text);
        Assert.Contains("Points:", text);
        Assert.Contains("Role:** Member", text);
    }

    [Fact]
    public async Task Whoami_shows_site_administrator_as_administrator_to_the_caller()
    {
        var fixture = new ApiTestFixture();
        await fixture.CreateAndDispatchUserAsync(1, TestUsers.ValidDiscordAccount(501));
        fixture.EventDispatcher.Dispatch(await fixture.UserRoleService.ChangeRoleAsync(501, 501, AppRole.Member, AppRole.SiteAdministrator));

        var text = Content(await Run(fixture, Command("whoami", 501)));

        Assert.Contains("Role:** SiteAdministrator", text);
    }

    [Fact]
    public async Task Unlinked_caller_is_refused_politely()
    {
        var response = await Run(new ApiTestFixture(), Command("whoami", 999));

        Assert.Contains("aren't a linked", Content(response));
    }

    [Fact]
    public async Task Deactivated_caller_is_refused()
    {
        var fixture = new ApiTestFixture();
        var user = await fixture.CreateAndDispatchUserAsync(1, TestUsers.ValidDiscordAccount(502));
        user.Deactivate(1);
        fixture.EventDispatcher.Dispatch(await fixture.UserRepository.SaveAsync(user));

        Assert.Contains("aren't a linked", Content(await Run(fixture, Command("whoami", 502))));
    }

    [Theory]
    [InlineData(AppRole.Member, false)]
    [InlineData(AppRole.Administrator, false)]
    [InlineData(AppRole.Owner, true)]
    [InlineData(AppRole.SiteAdministrator, true)]
    public async Task Owner_only_command_is_gated_by_site_role(AppRole role, bool allowed)
    {
        var fixture = new ApiTestFixture();
        await fixture.CreateAndDispatchUserAsync(1, TestUsers.ValidDiscordAccount(600));
        if (role != AppRole.Member)
            fixture.EventDispatcher.Dispatch(await fixture.UserRoleService.ChangeRoleAsync(600, 600, AppRole.Member, role));

        var text = Content(await Run(fixture, Command("secret", 600)));

        Assert.Equal(!allowed, text.Contains("Only the clan owner"));
    }

    [Fact]
    public async Task Caller_in_a_dm_is_read_from_user()
    {
        var fixture = new ApiTestFixture();
        await fixture.CreateAndDispatchUserAsync(1, TestUsers.ValidDiscordAccount(503), [new RunescapeAccount("Solo")]);

        var text = Content(await Run(fixture, """{"type":2,"data":{"name":"whoami"},"user":{"id":"503"}}"""));

        Assert.Contains("Solo", text);
    }
}
