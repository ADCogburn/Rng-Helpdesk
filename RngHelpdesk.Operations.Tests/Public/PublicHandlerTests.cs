using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Common.Ranks;
using RngHelpdesk.Contracts.Public;
using RngHelpdesk.Domain.Users;
using RngHelpdesk.Operations.Public;

namespace RngHelpdesk.Operations.Tests.Public;

public class PublicHandlerTests
{
    private readonly OperationsTestFixture _fixture = new();

    private async Task<User> CreateMemberAsync(ulong discordId, string? rsn, int points = 0, bool active = true)
    {
        var accounts = rsn is null ? [] : new[] { new RunescapeAccount(rsn) };
        var user = await _fixture.CreateAndDispatchUserAsync(
            TestUsers.DefaultActingUserId,
            TestUsers.ValidDiscordAccount(discordId, $"discord{discordId}"),
            accounts);

        if (points > 0)
            user.AddClanPoints(TestUsers.DefaultActingUserId, points, "test");
        if (!active)
            user.Deactivate(TestUsers.DefaultActingUserId);

        if (points > 0 || !active)
            _fixture.EventDispatcher.Dispatch(await _fixture.UserRepository.SaveAsync(user));

        return user;
    }

    // -- Big drops --

    [Fact]
    public async Task BigDrops_ReturnsLatestThree_NewestFirst_WithRankAndIconFlag()
    {
        await CreateMemberAsync(10, "Zezima");
        var store = new Infrastructure.Persistence.Dink.InMemoryBigDropStore();
        var t = DateTimeOffset.UtcNow;
        for (var i = 1; i <= 4; i++)
            await store.AddAsync([new RngHelpdesk.Contracts.Dink.NewBigDrop(t.AddMinutes(i), "Zezima", i, $"Item {i}", 1, 2_000_000, "Zulrah")]);
        await store.SaveAsync(4, new RngHelpdesk.Contracts.Dink.ItemIcon([1], "image/png"));

        var result = await new GetPublicBigDropsHandler(store, store, _fixture.UserSummaryProjection).Handle(new GetPublicBigDropsQuery());

        Assert.True(result.Success);
        Assert.Equal(["Item 4", "Item 3", "Item 2"], result.Value!.Drops.Select(d => d.ItemName));
        Assert.True(result.Value.Drops[0].HasIcon);
        Assert.False(result.Value.Drops[1].HasIcon);
        Assert.NotNull(result.Value.Drops[0].Rank);
    }

    [Fact]
    public async Task BigDrops_NoDrops_IsEmpty()
    {
        var store = new Infrastructure.Persistence.Dink.InMemoryBigDropStore();

        var result = await new GetPublicBigDropsHandler(store, store, _fixture.UserSummaryProjection).Handle(new GetPublicBigDropsQuery());

        Assert.Empty(result.Value!.Drops);
    }

    [Fact]
    public async Task BigDrops_UnlinkedMember_HasNoRank()
    {
        var store = new Infrastructure.Persistence.Dink.InMemoryBigDropStore();
        await store.AddAsync([new RngHelpdesk.Contracts.Dink.NewBigDrop(DateTimeOffset.UtcNow, "Gone", 1, "A", 1, 2_000_000, null)]);

        var result = await new GetPublicBigDropsHandler(store, store, _fixture.UserSummaryProjection).Handle(new GetPublicBigDropsQuery());

        Assert.Null(Assert.Single(result.Value!.Drops).Rank);
    }

    // -- Loot hiscores --

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private static readonly DateTimeOffset Dec15 = new(2026, 12, 15, 12, 0, 0, TimeSpan.Zero);

    private GetPublicLootHiscoresHandler Hiscores(Infrastructure.Persistence.Dink.InMemoryBigDropStore s)
        => new(s, s, _fixture.UserSummaryProjection, new FixedClock(Dec15));

    private static RngHelpdesk.Contracts.Dink.NewBigDrop Drop(DateTimeOffset at, string rsn, long price, int qty = 1)
        => new(at, rsn, 1, "Item", qty, price, null);

    [Fact]
    public async Task LootHiscores_RanksByValue_OneEntryPerMember_TopThree()
    {
        await CreateMemberAsync(20, "Alpha");
        var store = new Infrastructure.Persistence.Dink.InMemoryBigDropStore();
        var t = new DateTimeOffset(2026, 12, 2, 0, 0, 0, TimeSpan.Zero);
        await store.AddAsync([
            Drop(t, "Alpha", 5_000_000), Drop(t.AddDays(1), "Alpha", 9_000_000),
            Drop(t, "Bravo", 4_000_000), Drop(t, "Charlie", 3_000_000), Drop(t, "Delta", 2_000_000, 1)]);

        var result = await Hiscores(store).Handle(new GetPublicLootHiscoresQuery());

        Assert.Equal(["Alpha", "Bravo", "Charlie"], result.Value!.Entries.Select(e => e.RunescapeUsername));
        Assert.Equal(9_000_000, result.Value.Entries[0].PriceEach);
        Assert.Equal(new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero), result.Value.MonthStartUtc);
    }

    [Fact]
    public async Task LootHiscores_StackValueCountsQuantity_TieGoesToEarlierDrop()
    {
        var store = new Infrastructure.Persistence.Dink.InMemoryBigDropStore();
        var t = new DateTimeOffset(2026, 12, 2, 0, 0, 0, TimeSpan.Zero);
        await store.AddAsync([Drop(t.AddHours(2), "Late", 2_000_000), Drop(t, "Early", 1_000_000, 2), Drop(t, "Big", 1_000_000, 5)]);

        var result = await Hiscores(store).Handle(new GetPublicLootHiscoresQuery());

        Assert.Equal(["Big", "Early", "Late"], result.Value!.Entries.Select(e => e.RunescapeUsername));
    }

    [Fact]
    public async Task LootHiscores_MonthBoundary_UsesCalendarMonthUtc()
    {
        var store = new Infrastructure.Persistence.Dink.InMemoryBigDropStore();
        await store.AddAsync([
            Drop(new DateTimeOffset(2026, 11, 30, 23, 59, 59, TimeSpan.Zero), "Old", 50_000_000),
            Drop(new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero), "New", 1_000_000),
            Drop(new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero), "Next", 50_000_000)]);

        var result = await Hiscores(store).Handle(new GetPublicLootHiscoresQuery());

        Assert.Equal("New", Assert.Single(result.Value!.Entries).RunescapeUsername);
    }

    [Fact]
    public async Task LootHiscores_NothingThisMonth_IsEmpty()
    {
        var store = new Infrastructure.Persistence.Dink.InMemoryBigDropStore();
        await store.AddAsync([Drop(new DateTimeOffset(2026, 11, 10, 0, 0, 0, TimeSpan.Zero), "Old", 5_000_000)]);

        Assert.Empty((await Hiscores(store).Handle(new GetPublicLootHiscoresQuery())).Value!.Entries);
    }

    // -- Overview --

    [Fact]
    public async Task Overview_NoUsers_ReturnsZeroesAndEveryPointBasedRank()
    {
        var handler = new GetPublicOverviewHandler(_fixture.UserSummaryProjection, _fixture.RankThresholdProvider);

        var result = await handler.Handle(new GetPublicOverviewQuery());

        Assert.Equal(ResultStatus.Success, result.Status);
        Assert.Equal(0, result.Value!.ActiveMemberCount);
        Assert.Equal(0, result.Value.TotalClanPoints);
        Assert.Equal(12, result.Value.RankDistribution.Count);
        Assert.All(result.Value.RankDistribution, r => Assert.Equal(0, r.Count));
    }

    [Fact]
    public async Task Overview_CountsActiveUsersOnly()
    {
        await CreateMemberAsync(101, "Alpha", points: 100);
        await CreateMemberAsync(102, "Bravo");
        await CreateMemberAsync(103, "Gone", points: 500, active: false);
        var handler = new GetPublicOverviewHandler(_fixture.UserSummaryProjection, _fixture.RankThresholdProvider);

        var result = await handler.Handle(new GetPublicOverviewQuery());

        Assert.Equal(2, result.Value!.ActiveMemberCount);
        Assert.Equal(100, result.Value.TotalClanPoints);
        Assert.Equal(2, result.Value.RankDistribution.Sum(r => r.Count));
        Assert.Equal(1, result.Value.RankDistribution.Single(r => r.Rank.Name == "Bronze").Count);
    }

    // -- Ranks --

    [Fact]
    public async Task Ranks_ReturnsLadderAscendingByPoints()
    {
        var handler = new GetPublicRanksHandler(_fixture.RankThresholdProvider);

        var result = await handler.Handle(new GetPublicRanksQuery());

        Assert.Equal(ResultStatus.Success, result.Status);
        Assert.Equal(12, result.Value!.Ranks.Count);
        Assert.Equal(RankRef.Point(1, "Bronze"), result.Value.Ranks[0].Rank);
        Assert.Equal(RankRef.Point(12, "Dragonstone"), result.Value.Ranks[^1].Rank);
        Assert.Equal(result.Value.Ranks.OrderBy(r => r.PointsRequired).ToList(), result.Value.Ranks);
    }
}
