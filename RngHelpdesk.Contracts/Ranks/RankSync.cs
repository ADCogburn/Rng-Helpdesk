namespace RngHelpdesk.Contracts.Ranks;

public sealed class GetRankSyncQuery
{
    public ulong ActingUserId { get; init; }
}

public enum RankSyncStatus
{
    /// <summary>The site rank is higher than the clan role in Wise Old Man: change it in game.</summary>
    NeedsRankUp,
    /// <summary>The clan role in Wise Old Man is higher than the site rank.</summary>
    ClanRankHigher,
    /// <summary>The two differ and at least one isn't a rank the site knows how to order.</summary>
    Mismatch,
    /// <summary>None of the member's RSNs is in the Wise Old Man group.</summary>
    NotInGroup,
}

/// <param name="Rsn">The RSN compared: the first one found in the group, else the member's first.</param>
/// <param name="WomRole">The role in the group, as Wise Old Man names it (e.g. <c>deputy_owner</c>); null when not in the group.</param>
public sealed record RankSyncItem(ulong UserId, string Rsn, string SiteRank, string? WomRole, RankSyncStatus Status);

/// <param name="Configured">False when no Wise Old Man group is set, so nothing can be compared.</param>
/// <param name="Error">Set when Wise Old Man couldn't be read.</param>
public sealed record RankSyncView(bool Configured, string? Error, IReadOnlyList<RankSyncItem> Items);
