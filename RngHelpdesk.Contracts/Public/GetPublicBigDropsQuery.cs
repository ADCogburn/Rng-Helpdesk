using RngHelpdesk.Contracts.Common.Ranks;

namespace RngHelpdesk.Contracts.Public;

public sealed class GetPublicBigDropsQuery
{
    /// <summary>How many drops the landing page shows.</summary>
    public const int Count = 3;
}

public sealed class GetPublicBigDropsResponse
{
    public IReadOnlyList<PublicBigDropItem> Drops { get; init; } = [];
}

/// <param name="Rank">The member's current point rank, or null when the RSN is no longer linked to an active member.</param>
/// <param name="HasIcon">True when the icon is stored and served by <c>public/items/{itemId}/icon</c>.</param>
public sealed record PublicBigDropItem(
    string RunescapeUsername,
    RankRef? Rank,
    int ItemId,
    string ItemName,
    int Quantity,
    long PriceEach,
    string? Source,
    DateTimeOffset RecordedUtc,
    bool HasIcon);

public sealed record GetItemIconQuery(int ItemId);

public sealed record GetItemIconResponse(byte[] Content, string ContentType);
