using System.Security.Cryptography;
using System.Text;
using RngHelpdesk.Contracts.Events;
using RngHelpdesk.Domain.Events;
using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Infrastructure.Users;

namespace RngHelpdesk.Operations.Events;

/// <summary>
/// Mirrors clan events onto Wise Old Man, one competition per event holding all its metrics. The site stays the source of truth:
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

        if (metrics.Count == 0)
            return;

        // An existing competition is kept and edited in place, so its link stays the same. Wise Old Man also
        // refuses to create one whose start has passed.
        var link = WomLink.Primary(existing) ?? existing.FirstOrDefault()
                   ?? new WomLink(ev.Id, metrics[0], null, null, null, null, null, null);
        var usernames = wom.LinksToGroup ? [] : await ParticipantUsernamesAsync(ev, ct);
        var spec = new WomCompetitionSpec(Clip(ev.Name, MaxTitleLength), metrics, ev.StartUtc, ev.EndUtc, usernames);

        if (!await PushLinkAsync(ev, link, spec, now, ct))
            return;

        // Competitions left over from one per metric go only once the kept one holds every metric.
        foreach (var extra in existing.Where(l => l.Metric != link.Metric))
            await DeleteLinkAsync(extra, now, ct);
    }

    /// <summary>Returns whether the competition on Wise Old Man matches the spec.</summary>
    private async Task<bool> PushLinkAsync(ClanEvent ev, WomLink link, WomCompetitionSpec spec, DateTimeOffset now, CancellationToken ct)
    {
        var hash = Hash(spec);

        if (link.WomId is not null && link.SyncedHash == hash)
        {
            if (ev.Status == EventStatus.Live && ev.EndUtc - now <= RefreshWindow)
                await RefreshAsync(link, ct);

            return true;
        }

        if (link.LastError is not null && link.LastAttemptUtc is { } last && now - last < RetryAfter)
            return false;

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
            return true;
        }
        catch (WomException ex)
        {
            await links.SaveAsync(link with { LastError = ex.Message, LastAttemptUtc = now }, ct);
            return false;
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

    private static string Clip(string text, int max) => text.Length <= max ? text : text[..max].TrimEnd();

    private static string Hash(WomCompetitionSpec s)
    {
        var text = string.Join("\n", s.Title, string.Join("|", s.Metrics), s.StartsAt.UtcTicks, s.EndsAt.UtcTicks, string.Join("|", s.Participants));
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    }
}
