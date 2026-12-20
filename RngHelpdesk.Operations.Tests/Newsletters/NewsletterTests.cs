using Microsoft.Extensions.Logging.Abstractions;
using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Common.Ranks;
using RngHelpdesk.Contracts.Events;
using RngHelpdesk.Contracts.Newsletters;
using RngHelpdesk.Contracts.Public;
using RngHelpdesk.Contracts.Security;
using RngHelpdesk.Domain.Events;
using RngHelpdesk.Infrastructure.Persistence.Events;
using RngHelpdesk.Infrastructure.Persistence.Newsletters;
using RngHelpdesk.Operations.Common;
using RngHelpdesk.Operations.Newsletters;

namespace RngHelpdesk.Operations.Tests.Newsletters;

public class NewsletterTests
{
    // 2026-12-01 00:30: the month being drafted is November 2026.
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 0, 30, 0, TimeSpan.Zero);
    private static readonly DateOnly November = new(2026, 11, 1);

    private readonly OperationsTestFixture _fixture = new();
    private readonly InMemoryNewsletterStore _store = new();
    private readonly InMemoryClanEventStore _events = new();
    private readonly FakePoster _poster = new();
    private readonly FakeQuery<GetPublicClogHiscoresQuery, GetPublicClogHiscoresResponse> _clogs = new(new());
    private readonly FakeQuery<GetPublicLootHiscoresQuery, GetPublicLootHiscoresResponse> _loot = new(new());
    private readonly FakeQuery<GetPublicDeathHiscoresQuery, GetPublicDeathHiscoresResponse> _deaths = new(new());

    private sealed class FakePoster : INewsletterPoster
    {
        public bool IsConfigured { get; set; } = true;
        public bool Fail { get; set; }
        public List<(string Title, string Body)> Posted { get; } = [];

        public Task<string> PostAsync(string title, string body, CancellationToken ct = default)
        {
            if (Fail) throw new HttpRequestException("discord down");
            Posted.Add((title, body));
            return Task.FromResult("msg-1");
        }
    }

    private sealed class FakeQuery<TQ, TR>(TR response) : IQueryHandler<TQ, TR>
    {
        public List<TQ> Queries { get; } = [];
        public TR Response { get; set; } = response;

        public Task<QueryResult<TR>> Handle(TQ query, CancellationToken cancellationToken = default)
        {
            Queries.Add(query);
            return Task.FromResult(QueryResult<TR>.Ok(Response));
        }
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private NewsletterDraftBuilder Builder() => new(_events, _clogs, _loot, _deaths);
    private NewsletterDraftRunner Runner() => new(_store, _poster, Builder(), NullLogger<NewsletterDraftRunner>.Instance);
    private SaveNewsletterHandler Save() => new(_store, _fixture.UserSummaryProjection, new FixedClock(Now));
    private PostNewsletterHandler Post() => new(_store, _poster, _fixture.UserSummaryProjection, new FixedClock(Now), NullLogger<PostNewsletterHandler>.Instance);

    private async Task AddMemberAsync(ulong id, AppRole role = AppRole.Member)
    {
        await _fixture.CreateAndDispatchUserAsync(TestUsers.DefaultActingUserId, TestUsers.ValidDiscordAccount(id, $"user{id}"),
            [new RngHelpdesk.Domain.Users.RunescapeAccount($"rsn{id}")]);

        if (role != AppRole.Member)
            _fixture.EventDispatcher.Dispatch(await _fixture.UserRoleService.ChangeRoleAsync(id, id, AppRole.Member, role));
    }

    private Task<ClanEvent> AddEventAsync(string name, DateTimeOffset end, EventStatus status) =>
        _events.AddAsync(ClanEvent.Restore(0, name, "", EventCategory.Bossing, end.AddDays(-7), end, ["Zulrah"], null, true, 10,
            EventPoints.Default, status, 1, end.AddDays(-8)));

    [Fact]
    public async Task Runner_CreatesLastMonthsDraftOnce()
    {
        Assert.True(await Runner().RunAsync(Now));
        Assert.False(await Runner().RunAsync(Now.AddHours(5)));

        var n = Assert.Single(await _store.ListAsync());
        Assert.Equal(November, n.Month);
        Assert.Equal(NewsletterStatus.Draft, n.Status);
        Assert.Equal("RNG Helpdesk News, November 2026", n.Title);
        Assert.StartsWith("# Highlights from November, 2026", n.Body);
    }

    [Fact]
    public async Task Runner_CreatesNothingWhileNoChannelIsConfigured()
    {
        _poster.IsConfigured = false;

        Assert.False(await Runner().RunAsync(Now));
        Assert.Empty(await _store.ListAsync());
    }

    [Fact]
    public async Task Runner_DoesNotRecreateAPostedMonth()
    {
        await _store.TryCreateAsync(November, "t", "b", Now);
        await _store.MarkPostedAsync(November, 1, "m", Now);

        Assert.False(await Runner().RunAsync(Now.AddDays(10)));
    }

    [Fact]
    public async Task Builder_UsesLastMonthsWindowAndOnlyThatMonthsCompletedEvents()
    {
        await AddEventAsync("Slayer Sprint", new(2026, 11, 20, 0, 0, 0, TimeSpan.Zero), EventStatus.Completed);
        await AddEventAsync("October Race", new(2026, 10, 31, 23, 0, 0, TimeSpan.Zero), EventStatus.Completed);
        await AddEventAsync("Cancelled One", new(2026, 11, 10, 0, 0, 0, TimeSpan.Zero), EventStatus.Cancelled);
        await AddEventAsync("Still Final", new(2026, 11, 28, 0, 0, 0, TimeSpan.Zero), EventStatus.Finalizing);

        var (_, body) = await Builder().BuildAsync(ActivityPointsRunnerMonth());

        Assert.Contains("- **Slayer Sprint** (Bossing)", body);
        Assert.DoesNotContain("October Race", body);
        Assert.DoesNotContain("Cancelled One", body);
        Assert.DoesNotContain("Still Final", body);
        Assert.Equal(November.ToDateTime(TimeOnly.MinValue), _clogs.Queries.Single().Month!.Value.UtcDateTime);
        Assert.Equal(_clogs.Queries.Single().Month, _loot.Queries.Single().Month);
        Assert.Equal(_clogs.Queries.Single().Month, _deaths.Queries.Single().Month);
    }

    [Fact]
    public async Task Builder_ListsBoardsAndLeavesOutEmptyOnes()
    {
        _clogs.Response = new GetPublicClogHiscoresResponse
        {
            Entries = [new PublicClogItem("Zezima", null, 1, "Tumeken's guardian", 0.4, null, Now, false)]
        };
        _loot.Response = new GetPublicLootHiscoresResponse
        {
            Entries = [new PublicBigDropItem("Iron Bob", null, 2, "Twisted bow", 1, 1_402_000_000, null, Now, false)]
        };

        var (_, body) = await Builder().BuildAsync(ActivityPointsRunnerMonth());

        Assert.Contains("## Top clogs\n1. **Zezima** - Tumeken's guardian (0.4%)", body);
        Assert.Contains("## Biggest loot\n1. **Iron Bob** - Twisted bow, 1,402M gp", body);
        Assert.DoesNotContain("## Events", body);
        Assert.DoesNotContain("## Deaths", body);
    }

    [Fact]
    public async Task Builder_SaysSoWhenNothingHappened()
    {
        var (_, body) = await Builder().BuildAsync(ActivityPointsRunnerMonth());

        Assert.Contains("A quiet month", body);
    }

    private static MonthWindow ActivityPointsRunnerMonth() => RngHelpdesk.Operations.Points.ActivityPointsRunner.PreviousMonth(Now);

    [Fact]
    public async Task Save_EditsADraft_AndRefusesAPostedOne()
    {
        await AddMemberAsync(1, AppRole.Owner);
        await _store.TryCreateAsync(November, "Old", "old", Now);

        Assert.True((await Save().Handle(new SaveNewsletterCommand(1, November, " New ", "new body"))).Success);
        var saved = (await _store.GetAsync(November))!;
        Assert.Equal(("New", "new body"), (saved.Title, saved.Body));

        await _store.MarkPostedAsync(November, 1, "m", Now);
        var result = await Save().Handle(new SaveNewsletterCommand(1, November, "Again", "again"));

        Assert.False(result.Success);
        Assert.Equal("New", (await _store.GetAsync(November))!.Title);
    }

    [Fact]
    public async Task Save_And_Post_AreOwnerLevelOnly()
    {
        await AddMemberAsync(1, AppRole.Owner);
        await AddMemberAsync(2, AppRole.Administrator);
        await _store.TryCreateAsync(November, "T", "B", Now);

        Assert.False((await Save().Handle(new SaveNewsletterCommand(2, November, "x", "y"))).Success);
        Assert.False((await Post().Handle(new PostNewsletterCommand(2, November))).Success);
        Assert.Empty(_poster.Posted);
        Assert.False((await new GetNewslettersHandler(_store, _poster, _fixture.UserSummaryProjection).Handle(new GetNewslettersQuery { ActingUserId = 2 })).Success);
        Assert.True((await new GetNewslettersHandler(_store, _poster, _fixture.UserSummaryProjection).Handle(new GetNewslettersQuery { ActingUserId = 1 })).Success);
    }

    [Fact]
    public async Task Post_SendsOneEmbed_ThenIsReadOnly()
    {
        await AddMemberAsync(1, AppRole.Owner);
        await _store.TryCreateAsync(November, "Title", "Body", Now);

        Assert.True((await Post().Handle(new PostNewsletterCommand(1, November))).Success);

        Assert.Equal(("Title", "Body"), Assert.Single(_poster.Posted));
        var n = (await _store.GetAsync(November))!;
        Assert.Equal(NewsletterStatus.Posted, n.Status);
        Assert.Equal("msg-1", n.DiscordMessageId);
        Assert.Equal(1UL, n.PostedBy);

        Assert.False((await Post().Handle(new PostNewsletterCommand(1, November))).Success);
        Assert.False((await Save().Handle(new SaveNewsletterCommand(1, November, "x", "y"))).Success);
        Assert.Single(_poster.Posted);
    }

    [Fact]
    public async Task Post_RefusesATextOverDiscordsLimit()
    {
        await AddMemberAsync(1, AppRole.Owner);
        await _store.TryCreateAsync(November, "Title", new string('a', Newsletter.MaxPostLength + 1), Now);

        var result = await Post().Handle(new PostNewsletterCommand(1, November));

        Assert.False(result.Success);
        Assert.Contains("4,096", result.Error);
        Assert.Empty(_poster.Posted);
        Assert.Equal(NewsletterStatus.Draft, (await _store.GetAsync(November))!.Status);
    }

    [Fact]
    public async Task Post_WhenDiscordFails_StaysADraftAndCanBeRetried()
    {
        await AddMemberAsync(1, AppRole.Owner);
        await _store.TryCreateAsync(November, "Title", "Body", Now);
        _poster.Fail = true;

        Assert.False((await Post().Handle(new PostNewsletterCommand(1, November))).Success);
        Assert.Equal(NewsletterStatus.Draft, (await _store.GetAsync(November))!.Status);

        _poster.Fail = false;
        Assert.True((await Post().Handle(new PostNewsletterCommand(1, November))).Success);
    }

    [Fact]
    public async Task Post_WithNoChannel_Refuses()
    {
        await AddMemberAsync(1, AppRole.Owner);
        await _store.TryCreateAsync(November, "Title", "Body", Now);
        _poster.IsConfigured = false;

        Assert.False((await Post().Handle(new PostNewsletterCommand(1, November))).Success);
    }
}
