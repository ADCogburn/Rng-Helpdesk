using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using RngHelpdesk.Api.Discord;
using RngHelpdesk.Api.Discord.Applications;
using RngHelpdesk.Api.Discord.PointRequests;
using RngHelpdesk.Api.Tests.Controllers;
using RngHelpdesk.Contracts.PointRequests;
using RngHelpdesk.Contracts.Security;
using RngHelpdesk.Infrastructure.Persistence.Discord;

namespace RngHelpdesk.Api.Tests.Discord;

public class DiscordPointRequestTests
{
    private sealed class FakeApi : IDiscordApi
    {
        public List<(string Channel, JsonObject Message, string File)> Posted { get; } = [];
        public List<JsonObject> Edits { get; } = [];
        public List<string> FollowUps { get; } = [];
        public List<(ulong User, string Content)> Dms { get; } = [];
        public bool DmsOpen { get; set; } = true;
        public bool ImageOk { get; set; } = true;

        public Task<string> PostChannelMessageAsync(string channelId, JsonObject message, CancellationToken ct) => Task.FromResult("m");

        public Task<PostedMessage> PostChannelMessageWithFileAsync(string channelId, JsonObject message, string fileName, byte[] file, string contentType, CancellationToken ct)
        {
            Posted.Add((channelId, message, fileName));
            return Task.FromResult(new PostedMessage("msg1", "https://cdn.discordapp.com/attachments/1/2/" + fileName));
        }

        public Task<DownloadedImage?> DownloadImageAsync(string url, CancellationToken ct) =>
            Task.FromResult(ImageOk ? new DownloadedImage([1, 2, 3], "image/png") : null);

        public Task EditOriginalResponseAsync(string interactionToken, JsonObject message, CancellationToken ct)
        {
            Edits.Add(message);
            return Task.CompletedTask;
        }

        public Task FollowUpAsync(string interactionToken, string content, CancellationToken ct)
        {
            FollowUps.Add(content);
            return Task.CompletedTask;
        }

        public Task<bool> TrySendDirectMessageAsync(ulong userId, string content, CancellationToken ct)
        {
            if (DmsOpen) Dms.Add((userId, content));
            return Task.FromResult(DmsOpen);
        }
    }

    private sealed class Queued(Func<DiscordPointRequestFlow> flow) : IDiscordBackground, IServiceProvider
    {
        private readonly List<Func<IServiceProvider, CancellationToken, Task>> _work = [];
        public void Run(Func<IServiceProvider, CancellationToken, Task> work) => _work.Add(work);
        public object? GetService(Type t) => t == typeof(DiscordPointRequestFlow) ? flow() : null;

        public async Task DrainAsync()
        {
            foreach (var w in _work.ToList()) await w(this, default);
            _work.Clear();
        }
    }

    private sealed class Harness
    {
        public ApiTestFixture Fixture { get; } = new();
        public InMemoryPointRequestStore Store { get; } = new();
        public FakeApi Api { get; } = new();
        public Queued Background { get; }
        public DiscordInteractionHandler Handler { get; }

        public Harness(string reviewChannel = "999")
        {
            DiscordPointRequestFlow flow = null!;
            Background = new Queued(() => flow);
            flow = new DiscordPointRequestFlow(
                Store, Fixture.UserSummaryProjection, Api, Fixture.CreateAddPointsToUserHandler(
                    new DiscordPointsAwardNotifier(Api, Fixture.UserSummaryProjection, NullLogger<DiscordPointsAwardNotifier>.Instance)), Background,
                Options.Create(new DiscordOptions { ReviewChannelId = reviewChannel }), NullLogger<DiscordPointRequestFlow>.Instance);
            Handler = new DiscordInteractionHandler(Fixture.UserSummaryProjection, DiscordCommands.All, pointRequests: flow);
        }

        public async Task AddMemberAsync(ulong id, AppRole role = AppRole.Member)
        {
            await Fixture.CreateAndDispatchUserAsync(1, TestUsers.ValidDiscordAccount(id, "u" + id), []);
            if (role != AppRole.Member)
                Fixture.EventDispatcher.Dispatch(await Fixture.UserRoleService.ChangeRoleAsync(id, id, AppRole.Member, role));
        }

        public Task<JsonObject> Send(string body) => Handler.HandleAsync(body, default)!;

        public async Task<long> SubmitAsync(ulong caller)
        {
            await Send(Command(caller));
            await Background.DrainAsync();
            return Store.All.Last().Id;
        }
    }

    private static JsonObject Caller(ulong id) => new() { ["user"] = new JsonObject { ["id"] = id.ToString(), ["username"] = "u" + id } };

    private static string Command(ulong caller, string? description = "Taught a learner CoX", bool attach = true) =>
        new JsonObject
        {
            ["type"] = 2,
            ["token"] = "cmd",
            ["member"] = Caller(caller),
            ["data"] = new JsonObject
            {
                ["name"] = "request-points",
                ["options"] = new JsonArray(
                    new JsonObject { ["name"] = "description", ["type"] = 3, ["value"] = description },
                    attach ? new JsonObject { ["name"] = "screenshot", ["type"] = 11, ["value"] = "77" } : null),
                ["resolved"] = new JsonObject
                {
                    ["attachments"] = new JsonObject { ["77"] = new JsonObject { ["url"] = "https://cdn.discordapp.com/a/b.png" } }
                }
            }
        }.ToJsonString();

    private static string Press(string customId, ulong caller) =>
        new JsonObject { ["type"] = 3, ["token"] = "btn", ["member"] = Caller(caller), ["data"] = new JsonObject { ["custom_id"] = customId } }.ToJsonString();

    private static string ModalSubmit(string customId, string inputId, string value, ulong caller) =>
        new JsonObject
        {
            ["type"] = 5,
            ["token"] = "mod",
            ["member"] = Caller(caller),
            ["message"] = new JsonObject { ["embeds"] = new JsonArray(new JsonObject { ["title"] = "Point request" }) },
            ["data"] = new JsonObject
            {
                ["custom_id"] = customId,
                ["components"] = new JsonArray(new JsonObject
                {
                    ["type"] = 1,
                    ["components"] = new JsonArray(new JsonObject { ["type"] = 4, ["custom_id"] = inputId, ["value"] = value })
                })
            }
        }.ToJsonString();

    [Fact]
    public async Task Command_is_deferred_then_posts_the_screenshot_for_review()
    {
        var h = new Harness();
        await h.AddMemberAsync(100);

        var response = await h.Send(Command(100));
        Assert.Equal(5, response["type"]!.GetValue<int>());
        await h.Background.DrainAsync();

        var request = Assert.Single(h.Store.All);
        Assert.Equal(PointRequestStatus.Pending, request.Status);
        var (channel, message, file) = Assert.Single(h.Api.Posted);
        Assert.Equal("999", channel);
        Assert.Equal("attachment://" + file, message["embeds"]![0]!["image"]!["url"]!.GetValue<string>());
        Assert.Equal("points:approve:1", message["components"]![0]!["components"]![0]!["custom_id"]!.GetValue<string>());
        Assert.Contains("approve", h.Api.Edits.Last()["content"]!.GetValue<string>().ToLowerInvariant().Replace("with the admins", "approve"));
        Assert.Contains("https://cdn.discordapp.com", h.Store.ImageUrls[1]);
    }

    [Fact]
    public async Task Unlinked_caller_is_refused()
    {
        var h = new Harness();

        var response = await h.Send(Command(555));

        Assert.Contains("aren't a linked", response["data"]!["content"]!.GetValue<string>());
        Assert.Empty(h.Store.All);
    }

    [Fact]
    public async Task Missing_screenshot_or_description_is_refused()
    {
        var h = new Harness();
        await h.AddMemberAsync(100);

        var noImage = await h.Send(Command(100, attach: false));
        var noText = await h.Send(Command(100, description: "  "));

        Assert.Contains("screenshot", noImage["data"]!["content"]!.GetValue<string>());
        Assert.Contains("screenshot", noText["data"]!["content"]!.GetValue<string>());
        Assert.Empty(h.Store.All);
    }

    [Fact]
    public async Task Off_without_a_review_channel()
    {
        var h = new Harness(reviewChannel: "");
        await h.AddMemberAsync(100);

        var response = await h.Send(Command(100));

        Assert.Contains("aren't open", response["data"]!["content"]!.GetValue<string>());
    }

    [Fact]
    public async Task A_fourth_pending_request_is_refused()
    {
        var h = new Harness();
        await h.AddMemberAsync(100);
        for (var i = 0; i < 3; i++) await h.SubmitAsync(100);

        await h.Send(Command(100));
        await h.Background.DrainAsync();

        Assert.Equal(3, h.Store.All.Count);
        Assert.Contains("3 requests", h.Api.Edits.Last()["content"]!.GetValue<string>());
    }

    [Fact]
    public async Task A_bad_image_stores_nothing()
    {
        var h = new Harness();
        await h.AddMemberAsync(100);
        h.Api.ImageOk = false;

        await h.Send(Command(100));
        await h.Background.DrainAsync();

        Assert.Empty(h.Store.All);
        Assert.Contains("screenshot", h.Api.Edits.Last()["content"]!.GetValue<string>());
    }

    [Fact]
    public async Task Approve_button_opens_a_modal_with_default_two_points()
    {
        var h = new Harness();
        await h.AddMemberAsync(100);
        await h.AddMemberAsync(200, AppRole.Administrator);
        var id = await h.SubmitAsync(100);

        var response = await h.Send(Press($"points:approve:{id}", 200));

        Assert.Equal(9, response["type"]!.GetValue<int>());
        Assert.Equal("2", response["data"]!["components"]![0]!["components"]![0]!["value"]!.GetValue<string>());
    }

    [Fact]
    public async Task Only_staff_can_review()
    {
        var h = new Harness();
        await h.AddMemberAsync(100);
        await h.AddMemberAsync(300);
        var id = await h.SubmitAsync(100);

        var press = await h.Send(Press($"points:approve:{id}", 300));
        var submit = await h.Send(ModalSubmit($"points:approve-modal:{id}", "points", "5", 300));

        Assert.Contains("Only clan admins", press["data"]!["content"]!.GetValue<string>());
        Assert.Contains("Only clan admins", submit["data"]!["content"]!.GetValue<string>());
        Assert.Equal(PointRequestStatus.Pending, h.Store.All[0].Status);
    }

    [Fact]
    public async Task Approving_adds_the_points_once_and_DMs_the_member()
    {
        var h = new Harness();
        await h.AddMemberAsync(100);
        await h.AddMemberAsync(200, AppRole.Administrator);
        var id = await h.SubmitAsync(100);

        var first = await h.Send(ModalSubmit($"points:approve-modal:{id}", "points", "5", 200));
        await h.Background.DrainAsync();
        var second = await h.Send(ModalSubmit($"points:approve-modal:{id}", "points", "5", 200));

        Assert.Equal(6, first["type"]!.GetValue<int>());
        Assert.Contains("already approved", second["data"]!["content"]!.GetValue<string>());
        Assert.Equal(PointRequestStatus.Approved, h.Store.All[0].Status);
        Assert.Equal(5, h.Store.All[0].Points);
        Assert.Equal(5, (await h.Fixture.UserSummaryProjection.GetByIdAsync(100, default))!.ClanPoints);
        var dm = Assert.Single(h.Api.Dms); // one DM only: the shared sender's, not a second approval text
        Assert.Contains("You earned 5 clan points", dm.Content);
        Assert.Contains("You now have 5 points", dm.Content);
        Assert.Empty(h.Api.Edits.Last()["components"]!.AsArray());
    }

    [Fact]
    public async Task Approving_needs_a_positive_whole_number()
    {
        var h = new Harness();
        await h.AddMemberAsync(100);
        await h.AddMemberAsync(200, AppRole.Administrator);
        var id = await h.SubmitAsync(100);

        foreach (var bad in new[] { "0", "-3", "two", "1.5" })
        {
            var response = await h.Send(ModalSubmit($"points:approve-modal:{id}", "points", bad, 200));
            Assert.Contains("whole number", response["data"]!["content"]!.GetValue<string>());
        }

        Assert.Equal(PointRequestStatus.Pending, h.Store.All[0].Status);
    }

    [Fact]
    public async Task Declining_needs_a_reason_and_DMs_it()
    {
        var h = new Harness();
        await h.AddMemberAsync(100);
        await h.AddMemberAsync(200, AppRole.Administrator);
        var id = await h.SubmitAsync(100);

        var blank = await h.Send(ModalSubmit($"points:decline-modal:{id}", "reason", "  ", 200));
        Assert.Contains("reason is required", blank["data"]!["content"]!.GetValue<string>());

        await h.Send(ModalSubmit($"points:decline-modal:{id}", "reason", "Not enough proof", 200));
        await h.Background.DrainAsync();

        Assert.Equal(PointRequestStatus.Declined, h.Store.All[0].Status);
        Assert.Equal("Not enough proof", h.Store.DeclineReasons[id]);
        Assert.Contains("Not enough proof", Assert.Single(h.Api.Dms).Content);
        Assert.Equal(0, (await h.Fixture.UserSummaryProjection.GetByIdAsync(100, default))!.ClanPoints);
    }

    [Fact]
    public async Task A_failed_DM_still_keeps_the_decision()
    {
        var h = new Harness();
        await h.AddMemberAsync(100);
        await h.AddMemberAsync(200, AppRole.Administrator);
        var id = await h.SubmitAsync(100);
        h.Api.DmsOpen = false;

        await h.Send(ModalSubmit($"points:approve-modal:{id}", "points", "2", 200));
        await h.Background.DrainAsync();

        Assert.Equal(PointRequestStatus.Approved, h.Store.All[0].Status);
        Assert.Equal(2, (await h.Fixture.UserSummaryProjection.GetByIdAsync(100, default))!.ClanPoints);
        Assert.Empty(h.Api.Dms);
        Assert.Contains("Approved", h.Api.Edits.Last()["embeds"]!.AsArray().Last()!["description"]!.GetValue<string>());
    }
}

public class DiscordPointsAwardNotifierTests
{
    [Fact]
    public void Compose_ShowsAmountReasonTotalAndRank()
    {
        Assert.Equal(
            "You earned 10 clan points: Event: Cooking week (place 1). You now have 1,250 points (Gold).",
            DiscordPointsAwardNotifier.Compose(10, "Event: Cooking week (place 1)", 1250, "Gold"));
    }

    [Fact]
    public void Compose_WithoutTotal_StillSaysWhatWasEarned() =>
        Assert.Equal("You earned 5 clan points: monthly activity.", DiscordPointsAwardNotifier.Compose(5, "monthly activity", null, null));
}
