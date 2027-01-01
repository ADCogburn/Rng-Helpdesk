namespace RngHelpdesk.Infrastructure.Persistence.Contexts;

/// <summary>The single shared-token row (always <see cref="Id"/> 1). Only the token's hash is kept.</summary>
public sealed class DinkTokenRow
{
    public const int SingletonId = 1;

    public int Id { get; set; } = SingletonId;
    public string TokenHash { get; set; } = default!;
    public DateTime RotatedUtc { get; set; }
    public long RotatedBy { get; set; }
}

/// <summary>The single Primary webhook row (always <see cref="Id"/> 1). Blank means none.</summary>
public sealed class DinkPrimaryWebhookRow
{
    public const int SingletonId = 1;

    public int Id { get; set; } = SingletonId;
    public string WebhookUrl { get; set; } = "";
}

/// <summary>A type's override (a <see cref="DinkTypes"/> key). Blank <see cref="WebhookUrl"/> uses Primary; <see cref="Drop"/> turns the type off.</summary>
public sealed class DinkTypeWebhookRow
{
    public string Type { get; set; } = default!;
    public string WebhookUrl { get; set; } = "";
    public bool Drop { get; set; }
}

/// <summary>The <c>dinkAccountHash</c> bound to an RSN (stored lower-cased) on first use.</summary>
public sealed class DinkAccountBindingRow
{
    public string Rsn { get; set; } = default!;
    public string AccountHash { get; set; } = default!;
    public DateTime BoundUtc { get; set; }
}

public sealed class DinkRequestLogRow
{
    public long Id { get; set; }
    public DateTime ReceivedUtc { get; set; }
    public string? Type { get; set; }
    public string? Rsn { get; set; }
    public string? AccountHash { get; set; }
    public bool Accepted { get; set; }
    public string Outcome { get; set; } = "";
    public string Reason { get; set; } = default!;
    public string? DiscordOutcome { get; set; }
    public string? PayloadJson { get; set; }
}

/// <summary>One item stack worth at least 1M gp in total from an accepted LOOT notification.</summary>
public sealed class BigDropRow
{
    public long Id { get; set; }
    public DateTime RecordedUtc { get; set; }
    public string Rsn { get; set; } = default!;
    public int ItemId { get; set; }
    public string ItemName { get; set; } = default!;
    public int Quantity { get; set; }
    public long PriceEach { get; set; }
    public string? Source { get; set; }
}

/// <summary>An item's icon image, downloaded from the OSRS Wiki the first time a big drop of that item is recorded.</summary>
public sealed class ItemIconRow
{
    public int ItemId { get; set; }
    public byte[] Content { get; set; } = default!;
    public string ContentType { get; set; } = default!;
    public DateTime FetchedUtc { get; set; }
}

/// <summary>A clan application made through Discord's /apply command.</summary>
public sealed class ApplicationRow
{
    public long Id { get; set; }
    public long DiscordId { get; set; }
    public string DiscordUsername { get; set; } = default!;
    /// <summary>One RSN per line.</summary>
    public string Rsns { get; set; } = default!;
    public string FavoriteBoss { get; set; } = default!;
    /// <summary>Comma-separated.</summary>
    public string Interests { get; set; } = default!;
    public string HowFound { get; set; } = default!;
    public string Status { get; set; } = default!;
    public DateTime CreatedUtc { get; set; }
    public DateTime? DecidedUtc { get; set; }
    public long? DecidedBy { get; set; }
}

/// <summary>A clan event (<c>events.events</c>).</summary>
public sealed class ClanEventRow
{
    public long Id { get; set; }
    public string Name { get; set; } = default!;
    public string Description { get; set; } = "";
    public string Category { get; set; } = default!;
    public DateTime StartUtc { get; set; }
    public DateTime EndUtc { get; set; }
    /// <summary>One skill or boss per line.</summary>
    public string Metrics { get; set; } = default!;
    public long? TargetAmount { get; set; }
    public bool AutoEnroll { get; set; }
    public long MinimumGain { get; set; }
    public int ParticipationPoints { get; set; }
    public int ThirdPoints { get; set; }
    public int SecondPoints { get; set; }
    public int FirstPoints { get; set; }
    public string Status { get; set; } = default!;
    public long CreatedBy { get; set; }
    public DateTime CreatedUtc { get; set; }
}

/// <summary>A member's enrollment in an event and, once final, their result (<c>events.participants</c>).</summary>
public sealed class ClanEventParticipantRow
{
    public long EventId { get; set; }
    public long UserId { get; set; }
    public DateTime EnrolledUtc { get; set; }
    public bool HasResult { get; set; }
    public long? Gain { get; set; }
    public DateTime? ReachedTargetUtc { get; set; }
    public int? Place { get; set; }
    public int PointsAwarded { get; set; }
    public DateTime? PointsAppliedUtc { get; set; }
}

/// <summary>An event's Wise Old Man competition (<c>events.wom_competitions</c>). <c>Metric</c> only identifies the row.</summary>
public sealed class WomCompetitionRow
{
    public long EventId { get; set; }
    public string Metric { get; set; } = default!;
    public long? WomId { get; set; }
    public string? VerificationCode { get; set; }
    public string? SyncedHash { get; set; }
    public string? LastError { get; set; }
    public DateTime? LastAttemptUtc { get; set; }
    public DateTime? DeletedUtc { get; set; }
}

/// <summary>An event's Discord scheduled event (<c>events.discord_events</c>).</summary>
public sealed class DiscordEventRow
{
    public long EventId { get; set; }
    public string? ScheduledEventId { get; set; }
    public string? SyncedHash { get; set; }
    public string? LastError { get; set; }
    public DateTime? LastAttemptUtc { get; set; }
    public DateTime? DoneUtc { get; set; }
}

/// <summary>An NPC's image (key = lower-cased name), downloaded from the OSRS Wiki the first time it is a member's top killer.</summary>
public sealed class NpcImageRow
{
    public string Key { get; set; } = default!;
    public byte[] Content { get; set; } = default!;
    public string ContentType { get; set; } = default!;
    public DateTime FetchedUtc { get; set; }
}

/// <summary>A member's point request (<c>discord.point_requests</c>).</summary>
public sealed class PointRequestRow
{
    public long Id { get; set; }
    public long DiscordId { get; set; }
    public string DiscordUsername { get; set; } = default!;
    public string Description { get; set; } = default!;
    /// <summary>The screenshot as re-posted to the review channel by the bot.</summary>
    public string? ImageUrl { get; set; }
    public string? ReviewMessageId { get; set; }
    public string Status { get; set; } = default!;
    public int? Points { get; set; }
    public string? DeclineReason { get; set; }
    public DateTime CreatedUtc { get; set; }
    public DateTime? DecidedUtc { get; set; }
    public long? DecidedBy { get; set; }
}

/// <summary>How common a collection log item is (<c>dink.clog_rarity</c>), refreshed weekly from osrs-collection-log-data.</summary>
public sealed class ClogRarityRow
{
    public int ItemId { get; set; }
    public string Name { get; set; } = default!;
    public string Tab { get; set; } = default!;
    public double CompletionPercent { get; set; }
    public DateTimeOffset FetchedUtc { get; set; }
}

/// <summary>The single row of monthly activity award settings (<c>points.activity_settings</c>, Id always 1).</summary>
public sealed class ActivitySettingsRow
{
    public int Id { get; set; }
    public int MinimumXp { get; set; }
    public int Points { get; set; }
    public long? UpdatedBy { get; set; }
    public DateTime? UpdatedUtc { get; set; }
}

/// <summary>One member's activity award for one month (<c>points.activity_awards</c>), the guard against paying twice.</summary>
public sealed class ActivityAwardRow
{
    public DateOnly Month { get; set; }
    public long UserId { get; set; }
    public int Points { get; set; }
    public DateTime AwardedUtc { get; set; }
}

/// <summary>Marks a month's activity awards as finished (<c>points.activity_runs</c>).</summary>
public sealed class ActivityRunRow
{
    public DateOnly Month { get; set; }
    public DateTime CompletedUtc { get; set; }
}

/// <summary>One month's newsletter (<c>discord.newsletters</c>); the month is the key, so a month has one.</summary>
public sealed class NewsletterRow
{
    public DateOnly Month { get; set; }
    public string Title { get; set; } = default!;
    public string Body { get; set; } = default!;
    public string Status { get; set; } = default!;
    public DateTime CreatedUtc { get; set; }
    public DateTime? EditedUtc { get; set; }
    public DateTime? PostedUtc { get; set; }
    public long? PostedBy { get; set; }
    public string? DiscordMessageId { get; set; }
}

/// <summary>A UTC month whose members export was sent (<c>discord.export_runs</c>); the month is the key.</summary>
public sealed class ExportRunRow
{
    public DateOnly Month { get; set; }
    public DateTime StartedUtc { get; set; }
    public int? Sent { get; set; }
    public int? Failed { get; set; }
}

/// <summary>A Guides section (<c>guides.sections</c>). The normalized (lower-cased) name is unique.</summary>
public sealed class GuideSectionRow
{
    public int Id { get; set; }
    public string Name { get; set; } = default!;
    public string NormalizedName { get; set; } = default!;
    public int SortOrder { get; set; }
}

/// <summary>A Guides page (<c>guides.pages</c>): a guide (in a section) or a concept (none). The normalized name is unique, archived pages included.</summary>
public sealed class GuidePageRow
{
    public long Id { get; set; }
    public string Name { get; set; } = default!;
    public string NormalizedName { get; set; } = default!;
    public string Kind { get; set; } = default!;
    public int? SectionId { get; set; }
    public bool Locked { get; set; }
    public bool Archived { get; set; }
    public int CurrentVersion { get; set; }
    public DateTime CreatedUtc { get; set; }
}

/// <summary>One saved version of a page (<c>guides.page_versions</c>); never deleted.</summary>
public sealed class GuideVersionRow
{
    public long PageId { get; set; }
    public int Version { get; set; }
    public string Body { get; set; } = default!;
    public long MemberId { get; set; }
    public string? Summary { get; set; }
    public DateTime CreatedUtc { get; set; }
}

/// <summary>A <c>[[ ]]</c> link in a page's current text (<c>guides.page_links</c>); the target is a normalized page name, so renames and archives need no update.</summary>
public sealed class GuideLinkRow
{
    public long PageId { get; set; }
    public string TargetName { get; set; } = default!;
}

/// <summary>The single Guides settings row (<c>guides.settings</c>, id 1).</summary>
public sealed class GuideSettingsRow
{
    public int Id { get; set; }
    public int? MinimumRankId { get; set; }
    public long? UpdatedBy { get; set; }
    public DateTime? UpdatedUtc { get; set; }
}

/// <summary>The RSN a member chose to be shown as (<c>guides.display_names</c>).</summary>
public sealed class DisplayNameRow
{
    public long MemberId { get; set; }
    public string Name { get; set; } = default!;
}

/// <summary>A taught name-to-icon link (<c>guides.item_links</c>), shared by every editor; the key is the lower-cased name.</summary>
public sealed class GuideItemLinkRow
{
    public string NormalizedName { get; set; } = default!;
    public string Name { get; set; } = default!;
    public int ItemId { get; set; }
    public long CreatedBy { get; set; }
    public DateTime CreatedUtc { get; set; }
}
