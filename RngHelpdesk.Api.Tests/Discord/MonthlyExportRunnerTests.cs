using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using RngHelpdesk.Api.Discord;
using RngHelpdesk.Api.Tests.Controllers;
using RngHelpdesk.Contracts.Security;
using RngHelpdesk.Domain.Users;
using RngHelpdesk.Infrastructure.Persistence.Exports;

namespace RngHelpdesk.Api.Tests.Discord;

public class MonthlyExportRunnerTests
{
    private sealed class MemoryRunStore : IExportRunStore
    {
        public HashSet<DateOnly> Months { get; } = [];
        public Task<bool> TryClaimAsync(DateOnly month, DateTimeOffset now, CancellationToken ct = default) => Task.FromResult(Months.Add(month));
        public Task CompleteAsync(DateOnly month, int sent, int failed, CancellationToken ct = default) => Task.CompletedTask;
        public Task ReleaseAsync(DateOnly month, CancellationToken ct = default) { Months.Remove(month); return Task.CompletedTask; }
    }

    private sealed class CountingMessenger(bool succeed = true) : IDiscordDirectMessenger
    {
        public int Sent { get; private set; }
        public Task<bool> SendFileAsync(ulong userId, string content, string fileName, byte[] file, CancellationToken ct)
        {
            if (succeed) Sent++;
            return Task.FromResult(succeed);
        }
    }

    private static async Task<(MonthlyExportRunner Runner, CountingMessenger Messenger, MemoryRunStore Store)> Build(bool configured = true, bool succeed = true)
    {
        var f = new ApiTestFixture();
        await f.CreateAndDispatchUserAsync(1, TestUsers.ValidDiscordAccount(10), [new RunescapeAccount("One")]);
        f.EventDispatcher.Dispatch(await f.UserRoleService.ChangeRoleAsync(10, 10, AppRole.Member, AppRole.Owner));
        var messenger = new CountingMessenger(succeed);
        var store = new MemoryRunStore();
        var discord = Options.Create(configured
            ? new DiscordOptions { PublicKey = "k", ApplicationId = "a", BotToken = "t" }
            : new DiscordOptions());
        var export = new MembersExportService(f.UserSummaryProjection, messenger, TimeProvider.System);
        return (new MonthlyExportRunner(store, export, discord, NullLogger<MonthlyExportRunner>.Instance), messenger, store);
    }

    private static readonly DateTimeOffset AfterSendTime = new(2027, 2, 1, 14, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Sends_once_per_month_however_often_it_runs()
    {
        var (runner, messenger, _) = await Build();
        Assert.True(await runner.RunAsync(AfterSendTime));
        Assert.False(await runner.RunAsync(AfterSendTime.AddHours(1)));
        Assert.False(await runner.RunAsync(AfterSendTime.AddDays(10)));
        Assert.Equal(1, messenger.Sent);
    }

    [Fact]
    public async Task Catches_up_late_in_the_month_and_sends_again_next_month()
    {
        var (runner, messenger, _) = await Build();
        Assert.True(await runner.RunAsync(new DateTimeOffset(2027, 2, 9, 3, 0, 0, TimeSpan.Zero)));
        Assert.True(await runner.RunAsync(new DateTimeOffset(2027, 3, 1, 14, 5, 0, TimeSpan.Zero)));
        Assert.Equal(2, messenger.Sent);
    }

    [Fact]
    public async Task Waits_until_14_utc_on_the_first()
    {
        var (runner, messenger, _) = await Build();
        Assert.False(await runner.RunAsync(new DateTimeOffset(2027, 2, 1, 13, 59, 0, TimeSpan.Zero)));
        Assert.Equal(0, messenger.Sent);
    }

    [Fact]
    public async Task Does_nothing_while_discord_is_not_configured()
    {
        var (runner, messenger, store) = await Build(configured: false);
        Assert.False(await runner.RunAsync(AfterSendTime));
        Assert.Equal(0, messenger.Sent);
        Assert.Empty(store.Months);
    }

    [Fact]
    public async Task Gives_the_month_back_when_nobody_received_it()
    {
        var (runner, _, store) = await Build(succeed: false);
        Assert.False(await runner.RunAsync(AfterSendTime));
        Assert.Empty(store.Months);
    }
}
