using System.Security.Cryptography;
using System.Text;
using RngHelpdesk.Contracts.Events;
using RngHelpdesk.Domain.Events;
using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Infrastructure.Users;

namespace RngHelpdesk.Operations.Events;

/// <summary>
/// Mirrors clan events onto Wise Old Man, one competition per metric. The site stays the source of truth:
/// a failed push never stops an event; it is stored on the link, retried every few minutes and shown as a warning.
/// Every step is safe to repeat.
/// </summary>
public sealed class WomSync(
    IClanEventStore events,
    IWomCompetitionStore links,
    IWomClient wom,
    IUserSummaryReadStore users)
{
    public static readonly TimeSpan RetryAfter = TimeSpan.FromMinutes(5);
    /// <summary>Shortly before the end, participants are refreshed so that their last snapshot is recent.</summary>
    public static readonly TimeSpan RefreshWindow = TimeSpan.FromMinutes(10);
    public const int MaxTitleLength = 50;

    public async Task SyncAllAsync(DateTimeOffset now, CancellationToken ct = default)
    {
        var ids = new HashSet<long>(await links.ListEventIdsWithActiveLinksAsync(ct));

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
        var existing = (await links.ListAsync(ev.Id, ct)).Where(l => l.DeletedUtc is null).ToList();

        switch (ev.Status)
        {
            case EventStatus.Cancelled:
                foreach (var link in existing)
                    await DeleteLinkAsync(link, now, ct);
                break;

            case EventStatus.Upcoming or EventStatus.Live:
                await PushAsync(ev, existing, now, ct);
                break;
        }
    }

    private async Task PushAsync(ClanEvent ev, List<WomLink> existing, DateTimeOffset now, CancellationToken ct)
    {
        var metrics = ev.Metrics.Select(WomMetrics.Normalize).Where(m => m.Length > 0).Distinct().ToList();

        // Metrics taken off the event are removed from Wise Old Man.
        foreach (var gone in existing.Where(l => !metrics.Contains(l.Metric)))
            await DeleteLinkAsync(gone, now, ct);

        var usernames = wom.LinksToGroup ? [] : await ParticipantUsernamesAsync(ev, ct);

        foreach (var metric in metrics)
        {
            var link = existing.FirstOrDefault(l => l.Metric == metric) ?? new WomLink(ev.Id, metric, null, null, null, null, null, null);
            var spec = new WomCompetitionSpec(Title(ev, metrics.Count, metric), metric, ev.StartUtc, ev.EndUtc, usernames);
            var hash = Hash(spec);

            if (link.WomId is not null && link.SyncedHash == hash)
            {
                if (ev.Status == EventStatus.Live && ev.EndUtc - now <= RefreshWindow)
                    await RefreshAsync(link, ct);

                continue;
            }

            if (link.LastError is not null && link.LastAttemptUtc is { } last && now - last < RetryAfter)
                continue;

            try
            {
                if (link.WomId is null || link.VerificationCode is null)
                {
                    var created = await wom.CreateAsync(spec, ct);
                    link = link with { WomId = created.Id, VerificationCode = created.VerificationCode };
                    // Stored at once: the code is the only way to change the competition later.
                    await links.SaveAsync(link with { LastAttemptUtc = now }, ct);
                }
                else
                {
                    await wom.EditAsync(link.WomId.Value, link.VerificationCode, spec, ct);
                }

                await links.SaveAsync(link with { SyncedHash = hash, LastError = null, LastAttemptUtc = now }, ct);
            }
            catch (WomException ex)
            {
                await links.SaveAsync(link with { LastError = ex.Message, LastAttemptUtc = now }, ct);
            }
        }
    }

    private async Task RefreshAsync(WomLink link, CancellationToken ct)
    {
        try
        {
            await wom.UpdateAllAsync(link.WomId!.Value, link.VerificationCode!, ct);
        }
        catch (WomException)
        {
            // Best effort; Wise Old Man also refreshes participants on its own.
        }
    }

    private async Task DeleteLinkAsync(WomLink link, DateTimeOffset now, CancellationToken ct)
    {
        if (link.WomId is null || link.VerificationCode is null)
        {
            await links.SaveAsync(link with { DeletedUtc = now, LastError = null }, ct);
            return;
        }

        if (link.LastError is not null && link.LastAttemptUtc is { } last && now - last < RetryAfter)
            return;

        try
        {
            await wom.DeleteAsync(link.WomId.Value, link.VerificationCode, ct);
            await links.SaveAsync(link with { DeletedUtc = now, LastError = null, LastAttemptUtc = now }, ct);
        }
        catch (WomException ex)
        {
            await links.SaveAsync(link with { LastError = ex.Message, LastAttemptUtc = now }, ct);
        }
    }

    /// <summary>Every RSN of the people in the event. An upcoming auto-enroll event covers every active member.</summary>
    internal async Task<IReadOnlyList<string>> ParticipantUsernamesAsync(ClanEvent ev, CancellationToken ct)
    {
        IEnumerable<ulong> ids = ev.Status == EventStatus.Upcoming && ev.AutoEnroll
            ? (await users.GetAllAsync(ct)).Where(u => u.IsActive).Select(u => u.UserId)
            : (await events.GetParticipantsAsync(ev.Id, ct)).Select(p => p.UserId);

        var names = new List<string>();

        foreach (var id in ids)
        {
            var member = await users.GetByIdAsync(id, ct);

            if (member is { IsActive: true })
                names.AddRange(member.RunescapeAccounts.Select(a => a.Username));
        }

        return names.DistinctBy(WomMetrics.NormalizeUsername).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static string Title(ClanEvent ev, int metricCount, string metric)
    {
        if (metricCount <= 1)
            return Clip(ev.Name, MaxTitleLength);

        // Keep the metric suffix so competitions of one event stay distinguishable; clip the name instead.
        var suffix = $" ({metric})";
        return suffix.Length >= MaxTitleLength
            ? Clip(metric, MaxTitleLength)
            : Clip(ev.Name, MaxTitleLength - suffix.Length) + suffix;
    }

    private static string Clip(string text, int max) => text.Length <= max ? text : text[..max].TrimEnd();

    private static string Hash(WomCompetitionSpec s)
    {
        var text = string.Join("\n", s.Title, s.Metric, s.StartsAt.UtcTicks, s.EndsAt.UtcTicks, string.Join("|", s.Participants));
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    }
}
