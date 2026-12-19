using System.Security.Cryptography;
using System.Text;
using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Events;
using RngHelpdesk.Domain.Events;

namespace RngHelpdesk.Operations.Events;

/// <summary>
/// Mirrors clan events onto Discord as a native scheduled event: created for an upcoming event, edited when its
/// details change, deleted when the event is cancelled and left alone once it completes. A failed call is stored on
/// the link and retried every few minutes; it never stops an event. Every step is safe to repeat.
/// </summary>
public sealed class DiscordEventSync(
    IClanEventStore events,
    IDiscordEventLinkStore links,
    IDiscordEventClient discord,
    IWomCompetitionStore wom)
{
    public static readonly TimeSpan RetryAfter = TimeSpan.FromMinutes(5);
    public const int MaxNameLength = 100;
    public const int MaxDescriptionLength = 1000;
    private const string DefaultLocation = "Old School RuneScape";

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
        var link = await links.GetAsync(ev.Id, ct) ?? new DiscordEventLink(ev.Id, null, null, null, null, null);

        if (link.DoneUtc is not null)
            return;

        if (link.LastError is not null && link.LastAttemptUtc is { } last && now - last < RetryAfter)
            return;

        try
        {
            switch (ev.Status)
            {
                case EventStatus.Cancelled:
                    if (link.ScheduledEventId is not null)
                        await discord.DeleteScheduledEventAsync(link.ScheduledEventId, ct);

                    link = link with { DoneUtc = now };
                    break;

                case EventStatus.Upcoming or EventStatus.Live:
                    link = await PushAsync(ev, link, now, ct);
                    break;

                case EventStatus.Completed:
                    // Discord ends the card by itself.
                    if (link.ScheduledEventId is null)
                        return;

                    link = link with { DoneUtc = now };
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

    private async Task<DiscordEventLink> PushAsync(ClanEvent ev, DiscordEventLink link, DateTimeOffset now, CancellationToken ct)
    {
        // Discord refuses a new scheduled event that starts in the past.
        if (link.ScheduledEventId is null && ev.StartUtc <= now)
            return link;

        var spec = await SpecAsync(ev, ct);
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

    private async Task<DiscordScheduledEventSpec> SpecAsync(ClanEvent ev, CancellationToken ct)
    {
        // The card links to the event's Wise Old Man competition once there is one.
        var womId = (await wom.ListAsync(ev.Id, ct)).Where(l => l.DeletedUtc is null && l.WomId is not null).Select(l => l.WomId).FirstOrDefault();
        var location = womId is { } id ? $"https://wiseoldman.net/competitions/{id}" : DefaultLocation;
        return new(Cut(ev.Name, MaxNameLength), Cut(Describe(ev), MaxDescriptionLength), ev.StartUtc, ev.EndUtc, ev.Status == EventStatus.Live, location);
    }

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

    private static string Cut(string text, int max) => text.Length <= max ? text : text[..(max - 1)].TrimEnd() + "…";

    private static string Hash(DiscordScheduledEventSpec s)
    {
        // The start is left out once the event has begun, because Discord no longer lets it change.
        var start = s.Started ? "" : s.StartsAt.UtcTicks.ToString();
        var text = string.Join("\n", s.Name, s.Description, start, s.EndsAt.UtcTicks, s.Location);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    }
}
