using System.Security.Cryptography;
using System.Text;
using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Events;
using RngHelpdesk.Domain.Events;
using RngHelpdesk.Infrastructure.Users;

namespace RngHelpdesk.Operations.Events;

/// <summary>
/// Mirrors clan events onto Discord: a native scheduled event (created, edited, deleted on cancel), a start post
/// and a results post in the announcement channel. A failed call is stored on the link and retried every few minutes;
/// it never stops an event. Every step is safe to repeat and each post is made once.
/// </summary>
public sealed class DiscordEventSync(
    IClanEventStore events,
    IDiscordEventLinkStore links,
    IDiscordEventClient discord,
    IUserSummaryReadStore users)
{
    public static readonly TimeSpan RetryAfter = TimeSpan.FromMinutes(5);
    public const int MaxNameLength = 100;
    public const int MaxDescriptionLength = 1000;
    private const int MaxResultLines = 3;

    public async Task SyncAllAsync(DateTimeOffset now, CancellationToken ct = default)
    {
        if (!discord.IsConfigured)
            return;

        var ids = new HashSet<long>(await links.ListUnfinishedEventIdsAsync(ct));

        foreach (var ev in await events.ListOpenAsync(ct))
            ids.Add(ev.Id);

        foreach (var id in ids)
        {
            try
            {
                var ev = await events.GetAsync(id, ct);

                if (ev is not null)
                    await SyncEventAsync(ev, now, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                CommandHandler.OnUnexpectedException?.Invoke(ex);
            }
        }
    }

    public async Task SyncEventAsync(ClanEvent ev, DateTimeOffset now, CancellationToken ct = default)
    {
        var link = await links.GetAsync(ev.Id, ct) ?? new DiscordEventLink(ev.Id, null, null, null, null, null, null, null);

        if (link.DeletedUtc is not null || link.ResultsPostedUtc is not null)
            return;

        if (link.LastError is not null && link.LastAttemptUtc is { } last && now - last < RetryAfter)
            return;

        try
        {
            switch (ev.Status)
            {
                case EventStatus.Cancelled:
                    link = await DeleteScheduledAsync(link, now, ct);
                    break;

                case EventStatus.Upcoming or EventStatus.Live:
                    link = await PushScheduledAsync(ev, link, now, ct);

                    if (ev.Status == EventStatus.Live && link.StartPostedUtc is null)
                    {
                        await discord.PostAnnouncementAsync(StartPost(ev), ct);
                        link = link with { StartPostedUtc = now };
                    }
                    break;

                case EventStatus.Completed:
                    // Only events this feature already knows about get a results post.
                    if (link.LastAttemptUtc is null && link.ScheduledEventId is null && link.StartPostedUtc is null)
                        return;

                    await discord.PostAnnouncementAsync(await ResultsPostAsync(ev, ct), ct);
                    link = link with { ResultsPostedUtc = now };
                    break;

                default:
                    return;
            }

            await links.SaveAsync(link with { LastError = null, LastAttemptUtc = now }, ct);
        }
        catch (DiscordEventException ex)
        {
            await links.SaveAsync(link with { LastError = ex.Message, LastAttemptUtc = now }, ct);
        }
    }

    private async Task<DiscordEventLink> PushScheduledAsync(ClanEvent ev, DiscordEventLink link, DateTimeOffset now, CancellationToken ct)
    {
        // Discord refuses a new scheduled event that starts in the past; such an event only gets its posts.
        if (link.ScheduledEventId is null && ev.StartUtc <= now)
            return link;

        var spec = Spec(ev);
        var hash = Hash(spec);

        if (link.ScheduledEventId is null)
        {
            var id = await discord.CreateScheduledEventAsync(spec, ct);
            link = link with { ScheduledEventId = id, SyncedHash = hash };
            // Stored at once so a later failure cannot create a second copy.
            await links.SaveAsync(link with { LastAttemptUtc = now }, ct);
        }
        else if (link.SyncedHash != hash)
        {
            await discord.EditScheduledEventAsync(link.ScheduledEventId, spec, ct);
            link = link with { SyncedHash = hash };
        }

        return link;
    }

    private async Task<DiscordEventLink> DeleteScheduledAsync(DiscordEventLink link, DateTimeOffset now, CancellationToken ct)
    {
        if (link.ScheduledEventId is not null)
            await discord.DeleteScheduledEventAsync(link.ScheduledEventId, ct);

        return link with { DeletedUtc = now };
    }

    private static DiscordScheduledEventSpec Spec(ClanEvent ev) =>
        new(Cut(ev.Name, MaxNameLength), Cut(Describe(ev), MaxDescriptionLength), ev.StartUtc, ev.EndUtc, ev.Status == EventStatus.Live);

    private static string Describe(ClanEvent ev)
    {
        var lines = new List<string>();

        if (ev.Description.Length > 0)
            lines.Add(ev.Description);

        lines.Add($"{CategoryName(ev.Category)}: {string.Join(", ", ev.Metrics)}");

        if (ev.TargetAmount is { } target)
            lines.Add($"Target: {target:N0} XP");

        return string.Join("\n", lines);
    }

    private static string CategoryName(EventCategory category) => category switch
    {
        EventCategory.XpRace => "XP race",
        EventCategory.Bossing => "Bossing",
        _ => "Skilling"
    };

    private static string StartPost(ClanEvent ev) =>
        $"**{ev.Name}** has started! {CategoryName(ev.Category)}: {string.Join(", ", ev.Metrics)}.\n"
        + $"It ends <t:{ev.EndUtc.ToUnixTimeSeconds()}:F> (<t:{ev.EndUtc.ToUnixTimeSeconds()}:R>).";

    private async Task<string> ResultsPostAsync(ClanEvent ev, CancellationToken ct)
    {
        var participants = await events.GetParticipantsAsync(ev.Id, ct);
        var placed = participants.Where(p => p.Place is not null).OrderBy(p => p.Place).ThenByDescending(p => p.Gain ?? 0).ToList();
        var text = new StringBuilder($"**{ev.Name}** is over! Thank you to everyone who took part.");

        if (placed.Count == 0)
            return text.Append("\nNobody qualified for points this time.").ToString();

        text.Append("\n**Winners**");

        foreach (var p in placed.Where(p => p.Place <= MaxResultLines))
        {
            var member = await users.GetByIdAsync(p.UserId, ct);
            var rsn = member?.RunescapeAccounts.FirstOrDefault()?.Username ?? "A former member";
            text.Append($"\n{Medal(p.Place!.Value)} {rsn} (<@{p.UserId}>): {p.Gain ?? 0:N0} gained, +{p.PointsAwarded} points");
        }

        var others = placed.Count(p => p.Place > MaxResultLines);
        var awarded = participants.Count(p => p.PointsAwarded > 0);
        text.Append($"\n{awarded} member{(awarded == 1 ? "" : "s")} earned points");
        text.Append(others > 0 ? $", {others} more placed beyond the podium." : ".");
        return text.ToString();
    }

    private static string Medal(int place) => place switch { 1 => "🥇", 2 => "🥈", 3 => "🥉", _ => $"{place}." };

    private static string Cut(string text, int max) => text.Length <= max ? text : text[..(max - 1)].TrimEnd() + "…";

    private static string Hash(DiscordScheduledEventSpec s)
    {
        // The start is left out once the event has begun, because Discord no longer lets it change.
        var start = s.Started ? "" : s.StartsAt.UtcTicks.ToString();
        var text = string.Join("\n", s.Name, s.Description, start, s.EndsAt.UtcTicks);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    }
}
