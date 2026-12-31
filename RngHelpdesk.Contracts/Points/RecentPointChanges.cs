using RngHelpdesk.Contracts.Common.Ranks;

namespace RngHelpdesk.Contracts.Points;

public sealed class GetRecentPointChangesQuery
{
    public ulong ActingUserId { get; init; }
    public int Take { get; init; } = 200;
}

/// <summary>One point change for the admin "recent changes" page. <c>Source</c> is Activity, Event or Other.</summary>
public sealed record RecentPointChangeView(
    ulong UserId,
    string Name,
    int Delta,
    string Reason,
    string Source,
    DateTimeOffset OccurredAt,
    RankRef? RankBefore,
    RankRef? RankAfter);
