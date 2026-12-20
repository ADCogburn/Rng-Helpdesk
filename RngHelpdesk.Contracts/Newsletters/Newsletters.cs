namespace RngHelpdesk.Contracts.Newsletters;

public enum NewsletterStatus
{
    Draft,
    Posted
}

/// <summary>One month's newsletter. The month is the primary key, so there is at most one per month.</summary>
public sealed record Newsletter(
    DateOnly Month,
    string Title,
    string Body,
    NewsletterStatus Status,
    DateTimeOffset CreatedUtc,
    DateTimeOffset? EditedUtc,
    DateTimeOffset? PostedUtc,
    ulong? PostedBy,
    string? DiscordMessageId)
{
    /// <summary>Discord's limit for an embed title.</summary>
    public const int MaxTitleLength = 256;

    /// <summary>Discord's limit for an embed description; a longer body cannot be posted.</summary>
    public const int MaxPostLength = 4096;

    /// <summary>The most a draft may store, so the editor can go over the post limit while staff trim it.</summary>
    public const int MaxStoredLength = 20_000;
}

public interface INewsletterStore
{
    Task<Newsletter?> GetAsync(DateOnly month, CancellationToken ct = default);
    /// <summary>Every newsletter, newest month first.</summary>
    Task<IReadOnlyList<Newsletter>> ListAsync(CancellationToken ct = default);
    /// <summary>Inserts the draft; false when the month already has a newsletter, so a month is created once.</summary>
    Task<bool> TryCreateAsync(DateOnly month, string title, string body, DateTimeOffset now, CancellationToken ct = default);
    /// <summary>Saves a draft's text; false when the month has no draft (missing or already posted).</summary>
    Task<bool> UpdateDraftAsync(DateOnly month, string title, string body, DateTimeOffset now, CancellationToken ct = default);
    /// <summary>Marks a draft posted; false when it was not a draft.</summary>
    Task<bool> MarkPostedAsync(DateOnly month, ulong postedBy, string discordMessageId, DateTimeOffset now, CancellationToken ct = default);
}

/// <summary>Sends a newsletter to the Discord news channel. Off (not configured) while no channel is set.</summary>
public interface INewsletterPoster
{
    bool IsConfigured { get; }
    /// <summary>Posts one embed and returns the message id. Throws when Discord refuses.</summary>
    Task<string> PostAsync(string title, string body, CancellationToken ct = default);
}

public sealed class GetNewslettersQuery
{
    public ulong ActingUserId { get; init; }
}

public sealed record GetNewsletterQuery(ulong ActingUserId, DateOnly Month);

public sealed record SaveNewsletterCommand(ulong ActingUserId, DateOnly Month, string Title, string Body);

public sealed record PostNewsletterCommand(ulong ActingUserId, DateOnly Month);

public sealed record NewsletterSummaryView(DateOnly Month, string Title, NewsletterStatus Status, DateTimeOffset? PostedUtc);

/// <param name="Enabled">False while no news channel is configured: no drafts are created.</param>
public sealed record NewslettersView(bool Enabled, IReadOnlyList<NewsletterSummaryView> Items);

public sealed record NewsletterView(
    DateOnly Month,
    string Title,
    string Body,
    NewsletterStatus Status,
    DateTimeOffset CreatedUtc,
    DateTimeOffset? EditedUtc,
    DateTimeOffset? PostedUtc,
    string? PostedBy);
