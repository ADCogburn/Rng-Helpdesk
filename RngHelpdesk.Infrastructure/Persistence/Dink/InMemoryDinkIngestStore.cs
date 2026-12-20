using RngHelpdesk.Contracts.Dink;

namespace RngHelpdesk.Infrastructure.Persistence.Dink;

/// <summary>In-memory token, binding, routing and log stores in one object, for tests.</summary>
public sealed class InMemoryDinkIngestStore : IDinkTokenStore, IDinkAccountBindingStore, IDinkRoutingStore, IDinkRequestLog, IDinkDeathStore, IDinkClogStore
{
    private string? _tokenHash;
    private readonly Dictionary<string, string> _bindings = new(StringComparer.OrdinalIgnoreCase);
    private string _primary = "";
    private readonly Dictionary<string, DinkTypeRoute> _routes = new();
    private DateTimeOffset? _rotatedUtc;

    public List<DinkRequestLogEntry> Entries { get; } = [];

    public Task<string?> GetHashAsync(CancellationToken ct = default) => Task.FromResult(_tokenHash);

    public Task SetHashAsync(string hash, ulong rotatedBy, CancellationToken ct = default)
    {
        _tokenHash = hash;
        _rotatedUtc = DateTimeOffset.UtcNow;
        return Task.CompletedTask;
    }

    public Task<string> BindIfUnseenAsync(string rsn, string accountHash, CancellationToken ct = default)
    {
        _bindings.TryAdd(rsn, accountHash);
        return Task.FromResult(_bindings[rsn]);
    }

    public Task<DateTimeOffset?> GetRotatedUtcAsync(CancellationToken ct = default) => Task.FromResult(_rotatedUtc);

    public Task<DinkRouting> GetAsync(CancellationToken ct = default)
        => Task.FromResult(new DinkRouting(_primary, new Dictionary<string, DinkTypeRoute>(_routes)));

    public Task SetPrimaryAsync(string webhookUrl, CancellationToken ct = default)
    {
        _primary = webhookUrl;
        return Task.CompletedTask;
    }

    public Task SetTypeAsync(string type, string webhookUrl, bool drop, CancellationToken ct = default)
    {
        _routes[type] = new DinkTypeRoute(webhookUrl, drop);
        return Task.CompletedTask;
    }

    public Task AppendAsync(DinkRequestLogEntry entry, CancellationToken ct = default)
    {
        Entries.Add(entry);
        return Task.CompletedTask;
    }

    public Task<(IReadOnlyList<DinkLogItem> Items, int Total)> QueryAsync(
        DinkLogFilter filter, int page, int pageSize, CancellationToken ct = default)
    {
        var query = Entries.Select((e, i) => (Entry: e, Id: (long)i + 1)).Where(x =>
            (string.IsNullOrWhiteSpace(filter.Outcome) || x.Entry.Outcome == filter.Outcome)
            && (string.IsNullOrWhiteSpace(filter.Type) || string.Equals(x.Entry.Type, filter.Type.Trim(), StringComparison.OrdinalIgnoreCase))
            && (string.IsNullOrWhiteSpace(filter.Rsn) || string.Equals(x.Entry.Rsn, filter.Rsn.Trim(), StringComparison.OrdinalIgnoreCase))
            && (filter.FromUtc is null || x.Entry.ReceivedUtc >= filter.FromUtc)
            && (filter.ToUtc is null || x.Entry.ReceivedUtc <= filter.ToUtc))
            .OrderByDescending(x => x.Entry.ReceivedUtc).ThenByDescending(x => x.Id).ToList();

        IReadOnlyList<DinkLogItem> items = query.Skip((page - 1) * pageSize).Take(pageSize)
            .Select(x => new DinkLogItem(x.Id, x.Entry.ReceivedUtc, x.Entry.Type, x.Entry.Rsn, x.Entry.Accepted,
                x.Entry.Outcome, x.Entry.Reason, x.Entry.DiscordOutcome, x.Entry.PayloadJson)).ToList();

        return Task.FromResult((items, query.Count));
    }

    public Task<IReadOnlyList<DeathLogItem>> GetDeathsInRangeAsync(DateTimeOffset fromUtc, DateTimeOffset toUtc, CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<DeathLogItem>>(Entries
            .Select((e, i) => (e, Id: (long)i + 1))
            .Where(x => x.e.Type == "DEATH" && x.e.Accepted && x.e.Rsn is not null && x.e.ReceivedUtc >= fromUtc && x.e.ReceivedUtc < toUtc)
            .Select(x => new DeathLogItem(x.Id, x.e.ReceivedUtc, x.e.Rsn!, x.e.PayloadJson))
            .ToList());

    public Task<IReadOnlyList<ClogLogItem>> GetCollectionsInRangeAsync(DateTimeOffset fromUtc, DateTimeOffset toUtc, CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<ClogLogItem>>(Entries
            .Select((e, i) => (e, Id: (long)i + 1))
            .Where(x => x.e.Type == "COLLECTION" && x.e.Accepted && x.e.Rsn is not null && x.e.ReceivedUtc >= fromUtc && x.e.ReceivedUtc < toUtc)
            .Select(x => new ClogLogItem(x.Id, x.e.ReceivedUtc, x.e.Rsn!, x.e.PayloadJson))
            .ToList());
}
