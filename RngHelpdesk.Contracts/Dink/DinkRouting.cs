namespace RngHelpdesk.Contracts.Dink;

/// <summary>One Dink notification type. <see cref="Key"/> is Dink's <c>type</c> value.</summary>
public sealed record DinkType(string Key, string Label);

/// <summary>The fixed list of Dink notification types. Updated in code when Dink adds or removes one.</summary>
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
        new("TOA_UNIQUE", "ToA unique"),
        new("GROUP_STORAGE", "Group storage"),
        new("GROUP_BANK_CONTENTS", "Group bank contents"),
        new("GRAND_EXCHANGE", "Grand Exchange"),
        new("TRADE", "Trade"),
        new("CHAT", "Chat"),
        new("LOGIN", "Login"),
        new("LOGOUT", "Logout"),
        new("EXTERNAL_PLUGIN", "External"),
        new("LEAGUES_AREA", "Leagues area"),
        new("LEAGUES_MASTERY", "Leagues mastery"),
        new("LEAGUES_RELIC", "Leagues relic"),
        new("LEAGUES_TASK", "Leagues task")
    ];

    public static DinkType? Find(string? key)
        => All.FirstOrDefault(t => string.Equals(t.Key, key?.Trim(), StringComparison.OrdinalIgnoreCase));
}

/// <summary>A type with its stored webhook URL. Blank means the type is dropped.</summary>
public sealed record DinkTypeWebhook(string Type, string Label, string WebhookUrl);

/// <summary>Per-type webhook URLs, keyed by <see cref="DinkType.Key"/>. Missing or blank means dropped.</summary>
public interface IDinkRoutingStore
{
    Task<IReadOnlyDictionary<string, string>> GetWebhooksAsync(CancellationToken ct = default);

    /// <summary>Sets the type's webhook; an empty string clears it.</summary>
    Task SetWebhookAsync(string type, string webhookUrl, CancellationToken ct = default);
}

public sealed record GetDinkRoutingQuery(ulong ActingUserId = 0);

/// <summary>Every type with its webhook masked (see <see cref="DinkTypeWebhookView"/>).</summary>
public sealed record GetDinkRoutingResponse(IReadOnlyList<DinkTypeWebhookView> Types);

/// <param name="WebhookMasked">The webhook with its secret part replaced, or empty when none is set.</param>
public sealed record DinkTypeWebhookView(string Type, string Label, bool HasWebhook, string WebhookMasked);

/// <summary>Sets the type's webhook, or clears it (the type is then dropped) when blank.</summary>
public sealed record SetDinkTypeWebhookCommand(string Type, string? WebhookUrl, ulong ActingUserId = 0);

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
