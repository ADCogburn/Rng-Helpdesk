using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Events;
using RngHelpdesk.Domain.Events;
using RngHelpdesk.Infrastructure.Common;
using RngHelpdesk.Infrastructure.Users;
using RngHelpdesk.Operations.Points;

namespace RngHelpdesk.Operations.Events;

/// <summary>
/// Moves events through their lifecycle. Run it on a timer; every step is safe to repeat.
/// Upcoming goes Live at the start (auto-enroll events enroll every active member then).
/// Live goes Finalizing at the end. Finalizing waits for final data from <see cref="IEventProgressSource"/>;
/// once it arrives the results are stored, points are applied to each member once, and the event is Completed.
/// </summary>
public sealed class EventLifecycle(
    IClanEventStore store,
    IEventProgressSource source,
    IUserSummaryReadStore users,
    IUserRepository userRepository,
    IEventDispatcher dispatcher,
    WomSync? womSync = null,
    DiscordEventSync? discordSync = null,
    IPointsAwardNotifier? notifier = null)
{
    public async Task AdvanceAsync(DateTimeOffset now, CancellationToken ct = default)
    {
        foreach (var ev in await store.ListOpenAsync(ct))
        {
            try
            {
                await AdvanceEventAsync(ev, now, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // One broken event must not stop the others; it is retried on the next run.
                CommandHandler.OnUnexpectedException?.Invoke(ex);
            }
        }

        // After the steps above, so a just-started event is pushed with its members. Never blocks them.
        if (womSync is not null)
            await womSync.SyncAllAsync(now, ct);

        if (discordSync is not null)
            await discordSync.SyncAllAsync(now, ct);
    }

    private async Task AdvanceEventAsync(ClanEvent ev, DateTimeOffset now, CancellationToken ct)
    {
        if (ev.Start(now))
        {
            if (ev.AutoEnroll)
                await store.EnrollAsync(ev.Id, await ActiveMemberIdsAsync(ct), now, ct);

            await store.SaveAsync(ev, ct);
        }

        if (ev.BeginFinalizing(now))
            await store.SaveAsync(ev, ct);

        if (ev.Status == EventStatus.Finalizing)
            await TryCompleteAsync(ev, now, ct);
    }

    private async Task TryCompleteAsync(ClanEvent ev, DateTimeOffset now, CancellationToken ct)
    {
        var participants = await store.GetParticipantsAsync(ev.Id, ct);

        if (!participants.Any(p => p.HasResult))
        {
            var active = new List<ulong>();

            foreach (var p in participants)
            {
                if ((await users.GetByIdAsync(p.UserId, ct))?.IsActive == true)
                    active.Add(p.UserId);
            }

            var data = await source.GetFinalDataAsync(ev, active, ct);

            if (data is null)
                return; // Still waiting for final data.

            var byUser = data.Progress.GroupBy(p => p.UserId).ToDictionary(g => g.Key, g => g.First());
            var progress = active.Select(id => byUser.TryGetValue(id, out var p) ? p : new ParticipantProgress(id, 0, null));
            var results = EventScoring.Score(ev.TargetAmount, ev.MinimumGain, ev.Points, progress);

            // Members who left the clan are not scored, but keep an empty result so the event can complete.
            var inactive = participants.Where(p => !active.Contains(p.UserId))
                .Select(p => new ParticipantResult(p.UserId, 0, null, null, 0));
            await store.SaveResultsAsync(ev.Id, results.Concat(inactive).ToList(), ct);
            participants = await store.GetParticipantsAsync(ev.Id, ct);
        }

        foreach (var p in participants.Where(p => p.PointsAppliedUtc is null))
        {
            if (p.PointsAwarded > 0)
            {
                var user = await userRepository.GetByIdAsync(p.UserId, ct);
                var placeText = p.Place is { } place ? $" (place {place})" : "";
                var reason = $"Event: {ev.Name}{placeText}";
                user.AddClanPoints(ev.CreatedBy, p.PointsAwarded, reason);
                dispatcher.Dispatch(await userRepository.SaveAsync(user, ct));
                if (notifier is not null)
                    await notifier.NotifyAsync(p.UserId, p.PointsAwarded, reason, ct);
            }

            await store.MarkPointsAppliedAsync(ev.Id, p.UserId, now, ct);
        }

        ev.Complete();
        await store.SaveAsync(ev, ct);
    }

    private async Task<IReadOnlyCollection<ulong>> ActiveMemberIdsAsync(CancellationToken ct) =>
        (await users.GetAllAsync(ct)).Where(u => u.IsActive).Select(u => u.UserId).ToList();
}
