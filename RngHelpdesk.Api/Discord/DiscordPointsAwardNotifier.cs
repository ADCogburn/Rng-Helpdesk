using RngHelpdesk.Api.Discord.Applications;
using RngHelpdesk.Infrastructure.Users;
using RngHelpdesk.Operations.Points;

namespace RngHelpdesk.Api.Discord;

/// <summary>DMs a member from the bot when they earn clan points. Failures are logged and swallowed.</summary>
public sealed class DiscordPointsAwardNotifier(
    IDiscordApi api,
    IUserSummaryReadStore users,
    ILogger<DiscordPointsAwardNotifier> logger) : IPointsAwardNotifier
{
    public async Task NotifyAsync(ulong userId, int points, string reason, CancellationToken ct = default)
    {
        try
        {
            var member = await users.GetByIdAsync(userId, ct);
            var message = Compose(points, reason, member?.ClanPoints, member?.Rank.Name);
            var sent = await api.TrySendDirectMessageAsync(userId, message, ct);
            logger.LogInformation("Points DM to {UserId} for {Points} points: {Outcome}.", userId, points, sent ? "sent" : "failed");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Could not send the points DM to {UserId}.", userId);
        }
    }

    public static string Compose(int points, string reason, int? total, string? rank)
    {
        var message = $"You earned {points:N0} clan points: {reason}.";
        if (total is { } t)
            message += $" You now have {t:N0} points ({rank}).";
        return message;
    }
}
