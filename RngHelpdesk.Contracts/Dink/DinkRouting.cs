namespace RngHelpdesk.Contracts.Dink;

/// <summary>One Dink notification type. <see cref="Key"/> is Dink's <c>type</c> value.</summary>
public sealed record DinkType(string Key, string Label);

/// <summary>
/// The fixed list of routable Dink notification types, updated in code when Dink changes. LOGIN, LOGOUT, TOA_UNIQUE and
/// GROUP_BANK_CONTENTS are left out on purpose: Dink sends them through its metadata handler, and they are discarded
/// without a log row or a relay (<see cref="IsDiscarded"/>).
/// </summary>
public static class DinkTypes
{
    public static readonly IReadOnlyList<DinkType> All =
    [
        new("LOOT", "Loot"),
        new("COLLECTION", "Collection Log"),
        new("DEATH", "Death"),
        new("PLAYER_KILL", "Player Kill"),
        new("CLUE", "Clue"),
        new("SPEEDRUN", "Speedrun"),
        new("PET", "Pet"),
        new("LEVEL", "Level"),
        new("XP_MILESTONE", "XP Milestone"),
        new("QUEST", "Quest"),
        new("SLAYER", "Slayer"),
        new("KILL_COUNT", "Kill count"),
        new("COMBAT_ACHIEVEMENT", "Combat task"),
        new("ACHIEVEMENT_DIARY", "Diary"),
        new("BARBARIAN_ASSAULT_GAMBLE", "BA gamble"),
        new("GROUP_STORAGE", "Group storage"),
        new("GRAND_EXCHANGE", "Grand Exchange"),
        new("TRADE", "Trade"),
        new("CHAT", "Chat"),
        new("EXTERNAL_PLUGIN", "External"),
        new("LEAGUES_AREA", "Leagues area"),
        new("LEAGUES_MASTERY", "Leagues mastery"),
        new("LEAGUES_RELIC", "Leagues relic"),
        new("LEAGUES_TASK", "Leagues task")
    ];

    private static readonly HashSet<string> Discarded =
        new(["LOGIN", "LOGOUT", "TOA_UNIQUE", "GROUP_BANK_CONTENTS"], StringComparer.OrdinalIgnoreCase);

    /// <summary>True for payload types that are thrown away silently: never logged, never relayed.</summary>
    public static bool IsDiscarded(string? type) => type is not null && Discarded.Contains(type.Trim());

    public static DinkType? Find(string? key)
        => All.FirstOrDefault(t => string.Equals(t.Key, key?.Trim(), StringComparison.OrdinalIgnoreCase));
}

/// <summary>A type's stored override. A blank <see cref="WebhookUrl"/> means "use Primary"; <see cref="Drop"/> turns the type off.</summary>
public sealed record DinkTypeRoute(string WebhookUrl, bool Drop);

/// <summary>The Primary webhook plus per-type overrides.</summary>
public sealed record DinkRouting(string PrimaryWebhook, IReadOnlyDictionary<string, DinkTypeRoute> Types)
{
    /// <summary>The webhook a type relays to, or null when it is dropped (switched off, or nothing to fall back on).</summary>
    public string? Resolve(string type)
    {
        if (Types.TryGetValue(type, out var route))
        {
            if (route.Drop)
                return null;

            if (!string.IsNullOrWhiteSpace(route.WebhookUrl))
                return route.WebhookUrl;
        }

        return string.IsNullOrWhiteSpace(PrimaryWebhook) ? null : PrimaryWebhook;
    }
}

/// <summary>The Primary webhook and per-type overrides, keyed by <see cref="DinkType.Key"/>.</summary>
public interface IDinkRoutingStore
{
    Task<DinkRouting> GetAsync(CancellationToken ct = default);

    /// <summary>Sets the Primary webhook; an empty string clears it.</summary>
    Task SetPrimaryAsync(string webhookUrl, CancellationToken ct = default);

    /// <summary>Sets a type's override; an empty URL means "use Primary", and <paramref name="drop"/> switches the type off.</summary>
    Task SetTypeAsync(string type, string webhookUrl, bool drop, CancellationToken ct = default);
}

public sealed record GetDinkRoutingQuery(ulong ActingUserId = 0);

/// <summary>The Primary webhook and every type with its override, webhooks masked.</summary>
public sealed record GetDinkRoutingResponse(DinkPrimaryWebhookView Primary, IReadOnlyList<DinkTypeWebhookView> Types);

/// <param name="WebhookMasked">The webhook with its secret part replaced, or empty when none is set.</param>
public sealed record DinkPrimaryWebhookView(bool HasWebhook, string WebhookMasked);

/// <param name="HasOverride">True when the type has its own webhook; false means it uses Primary.</param>
/// <param name="Drop">True when the type is switched off (never relayed).</param>
/// <param name="WebhookMasked">The override with its secret part replaced, or empty when none is set.</param>
public sealed record DinkTypeWebhookView(string Type, string Label, bool HasOverride, string WebhookMasked, bool Drop);

/// <summary>Sets the Primary webhook, or clears it when blank.</summary>
public sealed record SetDinkPrimaryWebhookCommand(string? WebhookUrl, ulong ActingUserId = 0);

/// <summary>Sets a type's override (blank = use Primary) and whether the type is dropped.</summary>
public sealed record SetDinkTypeWebhookCommand(string Type, string? WebhookUrl, bool Drop = false, ulong ActingUserId = 0);

public sealed record RotateDinkTokenCommand(ulong ActingUserId = 0);

/// <summary>The new token, shown once. Only its hash is stored.</summary>
public sealed record RotateDinkTokenResponse(string Token);

public sealed record GetDinkTokenStatusQuery(ulong ActingUserId = 0);

public sealed record GetDinkTokenStatusResponse(bool Exists, DateTimeOffset? RotatedUtc);

public sealed record DinkLogFilter(
    string? Outcome = null,
    string? Type = null,
    string? Rsn = null,
    DateTimeOffset? FromUtc = null,
    DateTimeOffset? ToUtc = null);

public sealed record GetDinkLogQuery(DinkLogFilter Filter, int Page = 1, int PageSize = 50, ulong ActingUserId = 0);

public sealed record DinkLogItem(
    long Id, DateTimeOffset ReceivedUtc, string? Type, string? Rsn, bool Accepted,
    string Outcome, string Reason, string? DiscordOutcome, string? PayloadJson);

public sealed record GetDinkLogResponse(IReadOnlyList<DinkLogItem> Items, int Page, int PageSize, int Total);
