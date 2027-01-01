using RngHelpdesk.Contracts.Dink;
using RngHelpdesk.Domain.Users;
using RngHelpdesk.Infrastructure.Persistence.Dink;
using RngHelpdesk.Operations.Dink;

namespace RngHelpdesk.Operations.Tests.Admin;

public class DinkIngestHandlerTests
{
    private const string Token = "secret-token";
    private const string Hook = "https://discord.com/api/webhooks/1/abc";

    private readonly OperationsTestFixture _fixture = new();
    private readonly InMemoryDinkIngestStore _store = new();
    private readonly FakeDiscord _discord = new();
    private DinkRsnRateLimiter _limiter = new();
    private readonly DinkRelayDeduplicator _dedupe = new();

    private sealed class FakeDiscord : IDiscordWebhookClient
    {
        public List<(string Url, string Payload, byte[]? Screenshot)> Sent { get; } = [];
        public int FailFirst { get; set; }
        public Action? OnSend { get; set; }

        public Task<DiscordSendResult> SendAsync(string url, string payload, byte[]? shot, string? name, CancellationToken ct = default)
        {
            OnSend?.Invoke();

            if (FailFirst > 0)
            {
                FailFirst--;
                Sent.Add((url, payload, shot));
                return Task.FromResult(DiscordSendResult.Fail("Discord answered 500"));
            }

            Sent.Add((url, payload, shot));
            return Task.FromResult(DiscordSendResult.Ok());
        }
    }

    private readonly InMemoryBigDropStore _bigDrops = new();
    private readonly FakeIconFetcher _icons = new();

    private sealed class FakeIconFetcher : IItemIconFetcher
    {
        public bool Fail { get; set; }
        public List<string> Fetched { get; } = [];

        public Task<ItemIcon?> FetchAsync(int itemId, string itemName, CancellationToken ct = default)
        {
            Fetched.Add(itemName);
            return Task.FromResult<ItemIcon?>(Fail ? null : new ItemIcon([1], "image/png"));
        }
    }

    private IngestDinkNotificationHandler Handler() => new(
        _store, _store, _store, _store, _discord, _fixture.UserSummaryProjection, _limiter,
        TimeProvider.System, retryDelays: [TimeSpan.Zero, TimeSpan.Zero],
        bigDrops: new BigDropRecorder(_bigDrops, _bigDrops, _icons), deduplicator: _dedupe);

    private static string LootPayload(string items, string type = "LOOT")
        => $$$"""{"type":"{{{type}}}","playerName":"Zezima","dinkAccountHash":"h1","extra":{"source":"Zulrah","items":{{{items}}}}}""";

    private const string Whip = """{"id":4151,"quantity":1,"priceEach":1800000,"name":"Abyssal whip"}""";
    private const string Bones = """{"id":526,"quantity":5,"priceEach":120,"name":"Bones"}""";

    [Fact]
    public async Task Loot_RecordsOnlyItemsWorthAtLeastOneMillion_AndStoresIcon()
    {
        await SetUpAsync();

        await IngestAsync(LootPayload($"[{Whip},{Bones}]"));

        var drop = Assert.Single(await _bigDrops.GetLatestAsync(10));
        Assert.Equal(("Zezima", 4151, "Abyssal whip", 1, 1_800_000L, "Zulrah"), (drop.Rsn, drop.ItemId, drop.ItemName, drop.Quantity, drop.PriceEach, drop.Source));
        Assert.True(await _bigDrops.ExistsAsync(4151));
        Assert.Equal(["Abyssal whip"], _icons.Fetched);
    }

    [Fact]
    public async Task Loot_SeveralBigItems_AreSeveralDrops_AndIconIsFetchedOnce()
    {
        await SetUpAsync();

        await IngestAsync(LootPayload($"[{Whip},{Whip}]"));
        await IngestAsync(LootPayload($"[{Whip}]"));

        Assert.Equal(3, (await _bigDrops.GetLatestAsync(10)).Count);
        Assert.Single(_icons.Fetched);
    }

    [Fact]
    public async Task Loot_ExactlyOneMillion_Counts_JustUnderDoesNot()
    {
        await SetUpAsync();

        await IngestAsync(LootPayload("""[{"id":1,"quantity":1,"priceEach":1000000,"name":"A"},{"id":2,"quantity":1,"priceEach":999999,"name":"B"}]"""));

        Assert.Equal("A", Assert.Single(await _bigDrops.GetLatestAsync(10)).ItemName);
    }

    [Fact]
    public async Task Loot_StackWorthOneMillionInTotal_Counts()
    {
        await SetUpAsync();

        await IngestAsync(LootPayload("""[{"id":9342,"quantity":130,"priceEach":8358,"name":"Onyx bolts"},{"id":560,"quantity":300,"priceEach":210,"name":"Death rune"}]"""));

        var drop = Assert.Single(await _bigDrops.GetLatestAsync(10));
        Assert.Equal(("Onyx bolts", 130, 8358L), (drop.ItemName, drop.Quantity, drop.PriceEach));
    }

    [Fact]
    public async Task IconDownloadFailure_StillRecordsDropAndRelays()
    {
        await SetUpAsync();
        _icons.Fail = true;

        Assert.Equal(DinkIngestOutcome.Relayed, await IngestAsync(LootPayload($"[{Whip}]")));

        Assert.Single(await _bigDrops.GetLatestAsync(10));
        Assert.False(await _bigDrops.ExistsAsync(4151));
    }

    [Fact]
    public async Task NonLootType_AndRejectedRequests_RecordNothing()
    {
        await SetUpAsync();

        await IngestAsync(LootPayload($"[{Whip}]", type: "PET"));
        await IngestAsync(LootPayload($"[{Whip}]"), token: "nope");

        Assert.Empty(await _bigDrops.GetLatestAsync(10));
    }

    [Fact]
    public async Task Loot_WithMalformedItems_RecordsNothingAndDoesNotFail()
    {
        await SetUpAsync();

        Assert.Equal(DinkIngestOutcome.Relayed, await IngestAsync(LootPayload("""[{"id":"x"},5,{"priceEach":2000000}]""")));
        Assert.Empty(await _bigDrops.GetLatestAsync(10));
    }

    private async Task SetUpAsync(string rsn = "Zezima", string? primaryHook = Hook)
    {
        await _store.SetHashAsync(DinkTokenHash.Compute(Token), 1);
        if (primaryHook is not null)
            await _store.SetPrimaryAsync(primaryHook);
        await _fixture.CreateAndDispatchUserAsync(
            TestUsers.DefaultActingUserId, new DiscordAccount(10, "discord10"), [new RunescapeAccount(rsn)]);
    }

    private static string Payload(string type = "LOOT", string rsn = "Zezima", string hash = "h1")
        => $$"""{"type":"{{type}}","playerName":"{{rsn}}","dinkAccountHash":"{{hash}}","content":"hi"}""";

    private Task<DinkIngestOutcome> IngestAsync(string? payload, string token = Token, byte[]? shot = null)
        => Handler().Handle(new IngestDinkNotificationCommand(token, payload, shot, "image.png"))
            .ContinueWith(t => t.Result.Value!.Outcome);

    [Fact]
    public async Task BadToken_IsRejectedAndLogged_NothingSent()
    {
        await SetUpAsync();

        Assert.Equal(DinkIngestOutcome.InvalidToken, await IngestAsync(Payload(), token: "nope"));
        Assert.Empty(_discord.Sent);
        Assert.False(_store.Entries.Single().Accepted);
    }

    [Fact]
    public async Task NoTokenIssued_RejectsEverything()
    {
        await _fixture.CreateAndDispatchUserAsync(TestUsers.DefaultActingUserId, new DiscordAccount(10, "d"), [new RunescapeAccount("Zezima")]);

        Assert.Equal(DinkIngestOutcome.InvalidToken, await IngestAsync(Payload()));
        Assert.Empty(_discord.Sent);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("""{"type":"LOOT"}""")]
    [InlineData("")]
    public async Task BadPayload_IsRejectedAndLogged(string payload)
    {
        await SetUpAsync();

        Assert.Equal(DinkIngestOutcome.InvalidPayload, await IngestAsync(payload));
        Assert.Empty(_discord.Sent);
        Assert.Single(_store.Entries);
    }

    [Fact]
    public async Task UnlinkedRsn_IsRejected()
    {
        await SetUpAsync();

        Assert.Equal(DinkIngestOutcome.UnknownPlayer, await IngestAsync(Payload(rsn: "Stranger")));
        Assert.Empty(_discord.Sent);
        Assert.Equal("Stranger", _store.Entries.Single().Rsn);
    }

    [Fact]
    public async Task DeactivatedMember_IsRejected()
    {
        await SetUpAsync();
        var summary = await _fixture.UserSummaryProjection.GetByRunescapeUsernameAsync("Zezima");
        var user = await _fixture.UserRepository.GetByIdAsync(summary!.UserId);
        user.Deactivate(TestUsers.DefaultActingUserId);
        _fixture.EventDispatcher.Dispatch(await _fixture.UserRepository.SaveAsync(user));

        Assert.Equal(DinkIngestOutcome.InactiveMember, await IngestAsync(Payload()));
        Assert.Empty(_discord.Sent);
    }

    [Fact]
    public async Task HashMismatch_IsRejected_AfterFirstUseBinds()
    {
        await SetUpAsync();

        Assert.Equal(DinkIngestOutcome.Relayed, await IngestAsync(Payload(hash: "h1")));
        Assert.Equal(DinkIngestOutcome.Relayed, await IngestAsync(Payload(hash: "h1")));
        Assert.Equal(DinkIngestOutcome.HashMismatch, await IngestAsync(Payload(hash: "other")));
        Assert.Equal(2, _discord.Sent.Count);
    }

    [Fact]
    public async Task RsnMatchIgnoresCaseAndNonBreakingSpaces()
    {
        await SetUpAsync("Iron Man");

        Assert.Equal(DinkIngestOutcome.Relayed, await IngestAsync(Payload(rsn: "iron man")));
    }

    [Fact]
    public async Task Valid_RelaysOriginalPayloadAndScreenshot_ToPrimary()
    {
        await SetUpAsync();
        var shot = new byte[] { 1, 2, 3 };
        var payload = Payload();

        Assert.Equal(DinkIngestOutcome.Relayed, await IngestAsync(payload, shot: shot));

        var sent = Assert.Single(_discord.Sent);
        Assert.Equal(Hook, sent.Url);
        Assert.Equal(payload, sent.Payload);
        Assert.Equal(shot, sent.Screenshot);
        var entry = Assert.Single(_store.Entries);
        Assert.True(entry.Accepted);
        Assert.Equal(payload, entry.PayloadJson);
        Assert.Equal("LOOT", entry.Type);
    }

    [Fact]
    public async Task TypeWithOverride_GoesToIt_OthersUsePrimary()
    {
        await SetUpAsync();
        await _store.SetTypeAsync("DEATH", "https://discord.com/api/webhooks/2/d", false);
        await _store.SetTypeAsync("CHAT", "", false);

        await IngestAsync(Payload("DEATH"));
        await IngestAsync(Payload("LOOT"));
        await IngestAsync(Payload("CHAT"));

        Assert.Equal("https://discord.com/api/webhooks/2/d", _discord.Sent[0].Url);
        Assert.Equal(Hook, _discord.Sent[1].Url);
        Assert.Equal(Hook, _discord.Sent[2].Url);
    }

    [Theory]
    [InlineData("LOGIN")]
    [InlineData("LOGOUT")]
    [InlineData("TOA_UNIQUE")]
    [InlineData("GROUP_BANK_CONTENTS")]
    public async Task MetadataTypes_AreDiscardedSilently_NoLogRowNoRelay(string type)
    {
        await SetUpAsync();

        Assert.Equal(DinkIngestOutcome.Dropped, await IngestAsync(Payload(type)));
        Assert.Empty(_discord.Sent);
        Assert.Empty(_store.Entries);
        Assert.DoesNotContain(DinkTypes.All, t => t.Key == type);
    }

    [Fact]
    public async Task DroppedType_IsNotSent_EvenWithAnOverride()
    {
        await SetUpAsync();
        await _store.SetTypeAsync("DEATH", "https://discord.com/api/webhooks/2/d", true);

        Assert.Equal(DinkIngestOutcome.Dropped, await IngestAsync(Payload("DEATH")));
        Assert.Empty(_discord.Sent);
    }

    [Fact]
    public async Task NoPrimaryAndNoOverride_IsDropped()
    {
        await SetUpAsync(primaryHook: null);

        Assert.Equal(DinkIngestOutcome.Dropped, await IngestAsync(Payload("LOOT")));
        Assert.Empty(_discord.Sent);
    }

    [Theory]
    [InlineData("CHAT")]
    [InlineData("NOT_A_DINK_TYPE")]
    public async Task DroppedOrUnknownType_IsLoggedAsAccepted_ButNotSent(string type)
    {
        await SetUpAsync();
        await _store.SetTypeAsync("CHAT", "", true);

        Assert.Equal(DinkIngestOutcome.Dropped, await IngestAsync(Payload(type)));
        Assert.Empty(_discord.Sent);
        var entry = Assert.Single(_store.Entries);
        Assert.Equal("dropped", entry.DiscordOutcome);
        Assert.Equal("Dropped", entry.Outcome);
    }

    [Fact]
    public async Task DiscordFailure_RetriesThenSucceeds()
    {
        await SetUpAsync();
        _discord.FailFirst = 2;

        Assert.Equal(DinkIngestOutcome.Relayed, await IngestAsync(Payload()));
        Assert.Equal(3, _discord.Sent.Count);
    }

    [Fact]
    public async Task DiscordFailure_ExhaustsRetries_LogsAndReportsFailure()
    {
        await SetUpAsync();
        _discord.FailFirst = 10;

        Assert.Equal(DinkIngestOutcome.RelayFailed, await IngestAsync(Payload()));
        Assert.Equal(3, _discord.Sent.Count);
        var entry = Assert.Single(_store.Entries);
        Assert.False(entry.Accepted);
        Assert.Contains("500", entry.DiscordOutcome);
    }

    [Fact]
    public async Task RateLimit_AppliesPerRsn()
    {
        await SetUpAsync();
        _limiter = new DinkRsnRateLimiter(limit: 2);

        Assert.Equal(DinkIngestOutcome.Relayed, await IngestAsync(Payload()));
        Assert.Equal(DinkIngestOutcome.Relayed, await IngestAsync(Payload()));
        Assert.Equal(DinkIngestOutcome.RateLimited, await IngestAsync(Payload()));
        Assert.Equal(2, _discord.Sent.Count);
    }

    [Fact]
    public async Task ClientHangsUpMidRelay_StillLogsAndPostsOnce_AndTheRetryIsNotPostedAgain()
    {
        await SetUpAsync();
        using var hangUp = new CancellationTokenSource();
        _discord.OnSend = () => hangUp.Cancel();

        var first = await Handler().Handle(new IngestDinkNotificationCommand(Token, Payload(), null, null), hangUp.Token);
        _discord.OnSend = null;
        var retry = await Handler().Handle(new IngestDinkNotificationCommand(Token, Payload(), null, null));

        Assert.Equal(DinkIngestOutcome.Relayed, first.Value!.Outcome);
        Assert.Equal(DinkIngestOutcome.Relayed, retry.Value!.Outcome);
        Assert.Single(_discord.Sent);
        Assert.Equal(2, _store.Entries.Count);
    }

    [Fact]
    public async Task ClientHangsUpAndRelayFails_TheRetryIsSent()
    {
        await SetUpAsync();
        using var hangUp = new CancellationTokenSource();
        _discord.FailFirst = 3;
        _discord.OnSend = () => hangUp.Cancel();

        var first = await Handler().Handle(new IngestDinkNotificationCommand(Token, Payload(), null, null), hangUp.Token);
        _discord.OnSend = null;
        var retry = await Handler().Handle(new IngestDinkNotificationCommand(Token, Payload(), null, null));

        Assert.Equal(DinkIngestOutcome.RelayFailed, first.Value!.Outcome);
        Assert.Equal(DinkIngestOutcome.Relayed, retry.Value!.Outcome);
        Assert.Equal(4, _discord.Sent.Count);
    }

    [Fact]
    public async Task TwoIdenticalDrops_EachAnsweredNormally_BothPost()
    {
        await SetUpAsync();

        await IngestAsync(Payload());
        await IngestAsync(Payload());

        Assert.Equal(2, _discord.Sent.Count);
    }
}
