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

public sealed class GetPublicLootHiscoresQuery
{
    /// <summary>Any instant inside the month to cover (UTC); the current month when null.</summary>
    public DateTimeOffset? Month { get; init; }

    /// <summary>How many members the landing page shows.</summary>
    public const int Count = 3;
}

/// <param name="MonthStartUtc">First instant of the calendar month (UTC) the entries cover.</param>
public sealed class GetPublicLootHiscoresResponse
{
    public DateTimeOffset MonthStartUtc { get; init; }
    public IReadOnlyList<PublicBigDropItem> Entries { get; init; } = [];
}

public sealed record GetItemIconQuery(int ItemId);

public sealed record GetItemIconResponse(byte[] Content, string ContentType);

public sealed class GetPublicDeathHiscoresQuery
{
    /// <summary>Any instant inside the month to cover (UTC); the current month when null.</summary>
    public DateTimeOffset? Month { get; init; }

    /// <summary>How many members the landing page shows.</summary>
    public const int Count = 5;
}

/// <param name="ImageUrl">Either a path under the API (<c>/public/npcs/{key}/image</c>, stored) or the wiki image URL.</param>
public sealed record PublicTopKiller(string Name, string ImageUrl, int Deaths);

/// <param name="Rank">The member's current point rank, or null when the RSN is no longer linked to an active member.</param>
/// <param name="TopKiller">The most frequent known cause of death this month, or null when none is known.</param>
public sealed record PublicDeathHiscoreItem(string RunescapeUsername, RankRef? Rank, int Deaths, PublicTopKiller? TopKiller);

/// <param name="MonthStartUtc">First instant of the calendar month (UTC) the entries cover.</param>
public sealed class GetPublicDeathHiscoresResponse
{
    public DateTimeOffset MonthStartUtc { get; init; }
    public IReadOnlyList<PublicDeathHiscoreItem> Entries { get; init; } = [];
}

public sealed record GetNpcImageQuery(string Key);

public sealed record GetNpcImageResponse(byte[] Content, string ContentType);

public sealed class GetPublicClogHiscoresQuery
{
    /// <summary>Any instant inside the month to cover (UTC); the current month when null.</summary>
    public DateTimeOffset? Month { get; init; }

    /// <summary>How many members the landing page shows.</summary>
    public const int Count = 3;
}

/// <param name="Rank">The member's current point rank, or null when the RSN is no longer linked to an active member.</param>
/// <param name="CompletionPercent">The share of players (%) who have the item; lower is rarer.</param>
/// <param name="Source">Where it dropped from, when Dink said.</param>
public sealed record PublicClogItem(
    string RunescapeUsername, RankRef? Rank, int ItemId, string ItemName, double CompletionPercent,
    string? Source, DateTimeOffset RecordedUtc, bool HasIcon);

/// <param name="MonthStartUtc">First instant of the calendar month (UTC) the entries cover.</param>
public sealed class GetPublicClogHiscoresResponse
{
    public DateTimeOffset MonthStartUtc { get; init; }
    public IReadOnlyList<PublicClogItem> Entries { get; init; } = [];
}
