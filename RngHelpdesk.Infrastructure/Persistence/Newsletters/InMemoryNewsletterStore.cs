using RngHelpdesk.Contracts.Newsletters;

namespace RngHelpdesk.Infrastructure.Persistence.Newsletters;

/// <summary>For tests.</summary>
public sealed class InMemoryNewsletterStore : INewsletterStore
{
    private readonly Dictionary<DateOnly, Newsletter> _items = [];

    public Task<Newsletter?> GetAsync(DateOnly month, CancellationToken ct = default) =>
        Task.FromResult(_items.GetValueOrDefault(month));

    public Task<IReadOnlyList<Newsletter>> ListAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Newsletter>>(_items.Values.OrderByDescending(x => x.Month).ToList());

    public Task<bool> TryCreateAsync(DateOnly month, string title, string body, DateTimeOffset now, CancellationToken ct = default)
    {
        if (_items.ContainsKey(month))
            return Task.FromResult(false);

        _items[month] = new Newsletter(month, title, body, NewsletterStatus.Draft, now, null, null, null, null);
        return Task.FromResult(true);
    }

    public Task<bool> UpdateDraftAsync(DateOnly month, string title, string body, DateTimeOffset now, CancellationToken ct = default)
    {
        if (!_items.TryGetValue(month, out var n) || n.Status != NewsletterStatus.Draft)
            return Task.FromResult(false);

        _items[month] = n with { Title = title, Body = body, EditedUtc = now };
        return Task.FromResult(true);
    }

    public Task<bool> MarkPostedAsync(DateOnly month, ulong postedBy, string discordMessageId, DateTimeOffset now, CancellationToken ct = default)
    {
        if (!_items.TryGetValue(month, out var n) || n.Status != NewsletterStatus.Draft)
            return Task.FromResult(false);

        _items[month] = n with { Status = NewsletterStatus.Posted, PostedUtc = now, PostedBy = postedBy, DiscordMessageId = discordMessageId };
        return Task.FromResult(true);
    }
}
