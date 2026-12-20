using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using RngHelpdesk.Api.Discord;
using RngHelpdesk.Api.Discord.Applications;
using RngHelpdesk.Api.Tests.Controllers;
using RngHelpdesk.Contracts.Applications;
using RngHelpdesk.Contracts.Security;
using RngHelpdesk.Domain.Users;
using RngHelpdesk.Infrastructure.Persistence.Discord;

namespace RngHelpdesk.Api.Tests.Discord;

public class DiscordApplicationTests
{
    private sealed class FakeApi : IDiscordApi
    {
        public List<(string Channel, JsonObject Message)> Posted { get; } = [];
        public List<(string Token, JsonObject Message)> Edits { get; } = [];
        public List<string> FollowUps { get; } = [];
        public List<(ulong User, string Content)> Dms { get; } = [];
        public bool DmsOpen { get; set; } = true;

        public Task<string> PostChannelMessageAsync(string channelId, JsonObject message, CancellationToken ct)
        {
            Posted.Add((channelId, message));
            return Task.FromResult("msg1");
        }

        public Task EditOriginalResponseAsync(string interactionToken, JsonObject message, CancellationToken ct)
        {
            Edits.Add((interactionToken, message));
            return Task.CompletedTask;
        }

        public Task FollowUpAsync(string interactionToken, string content, CancellationToken ct)
        {
            FollowUps.Add(content);
            return Task.CompletedTask;
        }

        public Task<PostedMessage> PostChannelMessageWithFileAsync(string channelId, JsonObject message, string fileName, byte[] file, string contentType, CancellationToken ct) =>
            Task.FromResult(new PostedMessage("msg1", null));

        public Task<DownloadedImage?> DownloadImageAsync(string url, CancellationToken ct) => Task.FromResult<DownloadedImage?>(null);

        public Task<bool> TrySendDirectMessageAsync(ulong userId, string content, CancellationToken ct)
        {
            if (DmsOpen) Dms.Add((userId, content));
            return Task.FromResult(DmsOpen);
        }
    }

    private sealed class FakeHiscores : IHiscoresClient
    {
        public HashSet<string> Unknown { get; } = [];
        public bool Down { get; set; }

        public Task<HiscoreLookup> LookupAsync(string rsn, CancellationToken ct) => Task.FromResult(
            Down ? new HiscoreLookup(HiscoreStatus.Unavailable)
            : Unknown.Contains(rsn) ? new HiscoreLookup(HiscoreStatus.NotFound)
            : new HiscoreLookup(HiscoreStatus.Found, 2000, 123_456_789));
    }

    /// <summary>Holds the work instead of running it, so a test decides when it finishes.</summary>
    private sealed class QueuedBackground(IServiceProvider services) : IDiscordBackground
    {
        private readonly List<Func<IServiceProvider, CancellationToken, Task>> _work = [];
        public void Run(Func<IServiceProvider, CancellationToken, Task> work) => _work.Add(work);

        public async Task DrainAsync()
        {
            foreach (var w in _work.ToList()) await w(services, default);
            _work.Clear();
        }
    }

    private sealed class Services(DiscordApplicationFlow flow) : IServiceProvider
    {
        public object? GetService(Type serviceType) => serviceType == typeof(DiscordApplicationFlow) ? flow : null;
    }

    private sealed class Harness
    {
        public ApiTestFixture Fixture { get; } = new();
        public InMemoryApplicationStore Store { get; } = new();
        public FakeApi Api { get; } = new();
        public FakeHiscores Hiscores { get; } = new();
        public QueuedBackground Background { get; private set; } = null!;
        public DiscordInteractionHandler Handler { get; private set; } = null!;

        public Harness(string reviewChannel = "999")
        {
            var options = Options.Create(new DiscordOptions { ReviewChannelId = reviewChannel });
            var flow = new DiscordApplicationFlow(
                Store, Fixture.UserSummaryProjection, Fixture.UserSummaryProjection, Hiscores, Api,
                Fixture.CreateCreateUserHandler(), new Deferred(() => Background), options,
                NullLogger<DiscordApplicationFlow>.Instance);
            Background = new QueuedBackground(new Services(flow));
            var final = flow;
            Handler = new DiscordInteractionHandler(Fixture.UserSummaryProjection, DiscordCommands.All, applications: final);
        }

        private sealed class Deferred(Func<IDiscordBackground> target) : IDiscordBackground
        {
            public void Run(Func<IServiceProvider, CancellationToken, Task> work) => target().Run(work);
        }

        public Task<JsonObject> Send(string body) => Handler.HandleAsync(body, default)!;
    }

    private static JsonObject Caller(ulong caller, string username) =>
        new() { ["user"] = new JsonObject { ["id"] = caller.ToString(), ["username"] = username } };

    private static string Command(string name, ulong caller) =>
        new JsonObject
        {
            ["type"] = 2,
            ["data"] = new JsonObject { ["name"] = name },
            ["member"] = Caller(caller, "u" + caller)
        }.ToJsonString();

    private static JsonObject Text(string id, string value) =>
        new() { ["type"] = 18, ["component"] = new JsonObject { ["type"] = 4, ["custom_id"] = id, ["value"] = value } };

    private static string ModalSubmit(ulong caller, string rsns, string[]? interests = null) =>
        new JsonObject
        {
            ["type"] = 5,
            ["token"] = "tok",
            ["member"] = Caller(caller, "newbie"),
            ["data"] = new JsonObject
            {
                ["custom_id"] = "apply:modal",
                ["components"] = new JsonArray(
                    Text("rsns", rsns),
                    Text("boss", "Zulrah"),
                    new JsonObject
                    {
                        ["type"] = 18,
                        ["component"] = new JsonObject
                        {
                            ["type"] = 3,
                            ["custom_id"] = "interests",
                            ["values"] = new JsonArray((interests ?? ["pvm", "raids"]).Select(i => (JsonNode)JsonValue.Create(i)!).ToArray())
                        }
                    },
                    Text("found", "A friend"))
            }
        }.ToJsonString();

    private static string Press(string customId, ulong caller) =>
        new JsonObject
        {
            ["type"] = 3,
            ["token"] = "btn",
            ["member"] = Caller(caller, "reviewer"),
            ["data"] = new JsonObject { ["custom_id"] = customId },
            ["message"] = new JsonObject { ["embeds"] = new JsonArray(new JsonObject { ["title"] = "New clan application" }) }
        }.ToJsonString();

    private static async Task AddStaffAsync(Harness h, ulong id, AppRole role)
    {
        await h.Fixture.CreateAndDispatchUserAsync(1, TestUsers.ValidDiscordAccount(id, "staff" + id), []);
        if (role != AppRole.Member)
            h.Fixture.EventDispatcher.Dispatch(await h.Fixture.UserRoleService.ChangeRoleAsync(id, id, AppRole.Member, role));
    }

    [Fact]
    public async Task Apply_opens_a_modal_for_a_non_member()
    {
        var h = new Harness();

        var response = await h.Send(Command("apply", 700));

        Assert.Equal(9, response["type"]!.GetValue<int>());
        Assert.Equal("apply:modal", response["data"]!["custom_id"]!.GetValue<string>());
    }

    [Fact]
    public async Task Apply_modal_is_the_shared_definition_the_worker_also_returns()
    {
        var h = new Harness();
        var shared = JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "../../../../deploy/discord/apply-modal.json")))!;

        var response = await h.Send(Command("apply", 700));

        Assert.True(JsonNode.DeepEquals(shared, response));
        var ids = response["data"]!["components"]!.AsArray().Select(c => c!["component"]!["custom_id"]!.GetValue<string>());
        Assert.Equal(["rsns", "boss", "interests", "found"], ids);
    }

    [Fact]
    public async Task Apply_is_off_without_a_review_channel()
    {
        var h = new Harness(reviewChannel: "");

        var response = await h.Send(Command("apply", 700));

        Assert.Contains("aren't open", response["data"]!["content"]!.GetValue<string>());
    }

    [Fact]
    public async Task Apply_refuses_an_existing_member()
    {
        var h = new Harness();
        await h.Fixture.CreateAndDispatchUserAsync(1, TestUsers.ValidDiscordAccount(700), []);

        var response = await h.Send(Command("apply", 700));

        Assert.Contains("already a member", response["data"]!["content"]!.GetValue<string>());
    }

    [Fact]
    public async Task Submit_defers_then_posts_a_review_message_with_buttons()
    {
        var h = new Harness();

        var response = await h.Send(ModalSubmit(700, "Alpha\nBeta"));
        Assert.Equal(5, response["type"]!.GetValue<int>());
        await h.Background.DrainAsync();

        var post = Assert.Single(h.Api.Posted);
        Assert.Equal("999", post.Channel);
        var buttons = post.Message["components"]![0]!["components"]!.AsArray();
        Assert.Equal("apply:approve:1", buttons[0]!["custom_id"]!.GetValue<string>());
        Assert.Equal("apply:decline:1", buttons[1]!["custom_id"]!.GetValue<string>());
        var application = Assert.Single(h.Store.All);
        Assert.Equal(["Alpha", "Beta"], application.Rsns);
        Assert.Contains("with the admins", h.Api.Edits.Last().Message["content"]!.GetValue<string>());
    }

    [Theory]
    [InlineData("Not Real")]
    [InlineData("Way too long name here")]
    [InlineData("bad!name")]
    [InlineData("")]
    public async Task Submit_rejects_invalid_rsns_without_storing(string rsn)
    {
        var h = new Harness();
        h.Hiscores.Unknown.Add("Not Real");

        await h.Send(ModalSubmit(700, rsn));
        await h.Background.DrainAsync();

        Assert.Empty(h.Store.All);
        Assert.Empty(h.Api.Posted);
        Assert.Contains("couldn't take that application", h.Api.Edits.Last().Message["content"]!.GetValue<string>());
    }

    [Fact]
    public async Task Submit_rejects_an_rsn_already_linked_to_a_member()
    {
        var h = new Harness();
        await h.Fixture.CreateAndDispatchUserAsync(1, TestUsers.ValidDiscordAccount(800), [new RunescapeAccount("Taken")]);

        await h.Send(ModalSubmit(700, "Taken"));
        await h.Background.DrainAsync();

        Assert.Empty(h.Store.All);
        Assert.Contains("already linked", h.Api.Edits.Last().Message["content"]!.GetValue<string>());
    }

    [Fact]
    public async Task Submit_asks_to_retry_when_hiscores_are_down()
    {
        var h = new Harness();
        h.Hiscores.Down = true;

        await h.Send(ModalSubmit(700, "Alpha"));
        await h.Background.DrainAsync();

        Assert.Empty(h.Store.All);
        Assert.Contains("couldn't reach the hiscores", h.Api.Edits.Last().Message["content"]!.GetValue<string>());
    }

    [Fact]
    public async Task A_second_application_while_one_is_pending_is_refused()
    {
        var h = new Harness();
        await h.Send(ModalSubmit(700, "Alpha"));
        await h.Background.DrainAsync();

        var response = await h.Send(Command("apply", 700));

        Assert.Contains("already have an application", response["data"]!["content"]!.GetValue<string>());
        Assert.Single(h.Store.All);
    }

    [Theory]
    [InlineData(AppRole.Administrator)]
    [InlineData(AppRole.Onyx)]
    [InlineData(AppRole.Zenyte)]
    [InlineData(AppRole.DeputyOwner)]
    [InlineData(AppRole.Owner)]
    public async Task Any_admin_role_can_approve_which_creates_the_member_and_DMs_them(AppRole role)
    {
        var h = new Harness();
        await h.Send(ModalSubmit(700, "Alpha"));
        await h.Background.DrainAsync();
        await AddStaffAsync(h, 900, role);

        var response = await h.Send(Press("apply:approve:1", 900));
        Assert.Equal(6, response["type"]!.GetValue<int>());
        await h.Background.DrainAsync();

        var member = await h.Fixture.UserSummaryProjection.GetByIdAsync(700, default);
        Assert.NotNull(member);
        Assert.Equal(["Alpha"], member!.RunescapeAccounts.Select(a => a.Username));
        Assert.Equal(ApplicationStatus.Approved, h.Store.All[0].Status);
        var dm = Assert.Single(h.Api.Dms).Content;
        Assert.Contains("approved", dm);
        Assert.Contains("**Sign-in name:**", dm);
        Assert.Contains("**Temporary password:**", dm);
        Assert.Contains(CredentialDirectMessage.SignInUrl, dm);
        Assert.Empty(h.Api.FollowUps);
        Assert.DoesNotContain("Temporary password", h.Api.Edits.Last().Message.ToJsonString());
        Assert.Empty(h.Api.Edits.Last().Message["components"]!.AsArray());
    }

    [Fact]
    public async Task Decline_does_not_create_a_member_and_DMs_the_applicant()
    {
        var h = new Harness();
        await h.Send(ModalSubmit(700, "Alpha"));
        await h.Background.DrainAsync();
        await AddStaffAsync(h, 900, AppRole.Administrator);

        await h.Send(Press("apply:decline:1", 900));
        await h.Background.DrainAsync();

        Assert.Null(await h.Fixture.UserSummaryProjection.GetByIdAsync(700, default));
        Assert.Equal(ApplicationStatus.Declined, h.Store.All[0].Status);
        Assert.Contains("wasn't accepted", Assert.Single(h.Api.Dms).Content);
    }

    [Theory]
    [InlineData(AppRole.Member)]
    public async Task A_member_without_an_admin_role_cannot_press_the_buttons(AppRole role)
    {
        var h = new Harness();
        await h.Send(ModalSubmit(700, "Alpha"));
        await h.Background.DrainAsync();
        await AddStaffAsync(h, 900, role);

        var response = await h.Send(Press("apply:approve:1", 900));
        await h.Background.DrainAsync();

        Assert.Contains("Only clan admins", response["data"]!["content"]!.GetValue<string>());
        Assert.Equal(ApplicationStatus.Pending, h.Store.All[0].Status);
        Assert.Null(await h.Fixture.UserSummaryProjection.GetByIdAsync(700, default));
    }

    [Fact]
    public async Task A_stranger_cannot_press_the_buttons()
    {
        var h = new Harness();
        await h.Send(ModalSubmit(700, "Alpha"));
        await h.Background.DrainAsync();

        var response = await h.Send(Press("apply:approve:1", 12345));

        Assert.Contains("Only clan admins", response["data"]!["content"]!.GetValue<string>());
        Assert.Equal(ApplicationStatus.Pending, h.Store.All[0].Status);
    }

    [Fact]
    public async Task A_decided_application_cannot_be_decided_again()
    {
        var h = new Harness();
        await h.Send(ModalSubmit(700, "Alpha"));
        await h.Background.DrainAsync();
        await AddStaffAsync(h, 900, AppRole.Owner);
        await h.Send(Press("apply:decline:1", 900));
        await h.Background.DrainAsync();

        var response = await h.Send(Press("apply:approve:1", 900));

        Assert.Contains("already declined", response["data"]!["content"]!.GetValue<string>());
    }

    [Fact]
    public async Task Approve_is_refused_when_an_rsn_got_linked_in_the_meantime()
    {
        var h = new Harness();
        await h.Send(ModalSubmit(700, "Alpha"));
        await h.Background.DrainAsync();
        await AddStaffAsync(h, 900, AppRole.Owner);
        await h.Fixture.CreateAndDispatchUserAsync(1, TestUsers.ValidDiscordAccount(800), [new RunescapeAccount("Alpha")]);

        await h.Send(Press("apply:approve:1", 900));
        await h.Background.DrainAsync();

        Assert.Equal(ApplicationStatus.Pending, h.Store.All[0].Status);
        Assert.Contains("linked to a member", Assert.Single(h.Api.FollowUps));
        Assert.Null(await h.Fixture.UserSummaryProjection.GetByIdAsync(700, default));
    }

    [Fact]
    public async Task Closed_DMs_are_noted_on_the_review_message()
    {
        var h = new Harness();
        await h.Send(ModalSubmit(700, "Alpha"));
        await h.Background.DrainAsync();
        await AddStaffAsync(h, 900, AppRole.Owner);
        h.Api.DmsOpen = false;

        await h.Send(Press("apply:approve:1", 900));
        await h.Background.DrainAsync();

        var last = h.Api.Edits.Last().Message["embeds"]!.AsArray().Last()!["description"]!.GetValue<string>();
        Assert.Contains("couldn't DM", last);
        Assert.DoesNotContain("Temporary password", h.Api.Edits.Last().Message.ToJsonString());
        var handoff = Assert.Single(h.Api.FollowUps);
        Assert.Contains("**Temporary password:**", handoff);
        Assert.Contains("**Sign-in name:**", handoff);
        Assert.NotNull(await h.Fixture.UserSummaryProjection.GetByIdAsync(700, default));
        Assert.Equal(ApplicationStatus.Approved, h.Store.All[0].Status);
    }
}
