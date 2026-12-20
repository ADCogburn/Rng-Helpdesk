using Microsoft.Extensions.Logging;
using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Events;
using RngHelpdesk.Contracts.Points;
using RngHelpdesk.Contracts.Points.Commands;
using RngHelpdesk.Contracts.Security;
using RngHelpdesk.Infrastructure.Users;
using RngHelpdesk.Operations.Common;

namespace RngHelpdesk.Operations.Points;

/// <summary>Pause between Wise Old Man calls, to stay inside its request limit.</summary>
public sealed record ActivityPointsPace(TimeSpan Delay);

/// <summary>
/// Awards the monthly activity points. Once a month has ended and has no done marker, each active member's best single
/// RSN overall XP gain for that UTC month is read from Wise Old Man; members at or above the minimum get the points.
/// Safe to repeat: a per-member award row is claimed before points are applied, and the month is marked done at the end.
/// If Wise Old Man is unreachable the run stops and the next run starts again, so no month is skipped.
/// The points go through <see cref="AddPointsToUserHandler"/>, so each award sends its DM.
/// </summary>
public sealed class ActivityPointsRunner(
    IActivityPointsStore store,
    IUserSummaryReadStore users,
    IWomClient wom,
    ICommandHandler<AddPointsToUserRequest> addPoints,
    ILogger<ActivityPointsRunner> logger,
    ActivityPointsPace? pace = null)
{
    /// <summary>The calendar month before the one containing <paramref name="now"/> (UTC).</summary>
    public static MonthWindow PreviousMonth(DateTimeOffset now) => MonthWindow.Of(MonthWindow.Of(now).Start.AddDays(-1));

    /// <summary>True when the month was completed by this run.</summary>
    public async Task<bool> RunAsync(DateTimeOffset now, CancellationToken ct = default)
    {
        var month = PreviousMonth(now);
        var monthStart = DateOnly.FromDateTime(month.Start.UtcDateTime);

        if (await store.IsMonthDoneAsync(monthStart, ct))
            return false;

        var settings = await store.GetSettingsAsync(ct);
        var members = (await users.GetAllAsync(ct)).Where(u => u.IsActive).OrderBy(u => u.DateCreated).ToList();
        var actingUser = settings.UpdatedBy is { } editor && members.Any(m => m.UserId == editor && m.AppRole.HasOwnerAccess())
            ? editor
            : members.FirstOrDefault(m => m.AppRole == AppRole.Owner)?.UserId;

        if (actingUser is null)
        {
            logger.LogWarning("Activity points for {Month:yyyy-MM} wait for an active Owner to act as the awarding user.", month.Start);
            return false;
        }

        var claimed = await store.GetClaimedAsync(monthStart, ct);
        var reason = $"monthly activity, {month.Start:MMMM yyyy}";
        var awarded = 0;

        foreach (var member in members.Where(m => !claimed.Contains(m.UserId)))
        {
            // Best single RSN, so alts don't stack. A Wise Old Man failure aborts the run; it is retried later.
            long best = 0;
            foreach (var rsn in member.RunescapeAccounts)
            {
                if (pace is not null && pace.Delay > TimeSpan.Zero)
                    await Task.Delay(pace.Delay, ct);

                try
                {
                    best = Math.Max(best, await wom.GetOverallGainedAsync(rsn.Username, month.Start, month.End, ct));
                }
                catch (WomException ex)
                {
                    logger.LogWarning(ex, "Activity points for {Month:yyyy-MM} stopped: Wise Old Man failed. They will be retried.", month.Start);
                    return false;
                }
            }

            if (best < settings.MinimumXp)
                continue;

            if (!await store.TryClaimAsync(monthStart, member.UserId, settings.Points, now, ct))
                continue;

            var result = await addPoints.Handle(new AddPointsToUserRequest
            {
                ActingUserId = actingUser.Value,
                UserId = member.UserId,
                Points = settings.Points,
                Reason = reason
            }, ct);

            if (!result.Success)
            {
                logger.LogWarning("Activity points for member {UserId} failed: {Error}", member.UserId, result.Error);
                await store.ReleaseClaimAsync(monthStart, member.UserId, ct);
                return false;
            }

            awarded++;
        }

        await store.MarkMonthDoneAsync(monthStart, now, ct);
        logger.LogInformation("Activity points for {Month:yyyy-MM}: {Awarded} members awarded.", month.Start, awarded);
        return true;
    }
}
