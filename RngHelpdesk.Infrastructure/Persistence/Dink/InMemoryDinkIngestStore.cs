using RngHelpdesk.Contracts.Dink;

namespace RngHelpdesk.Infrastructure.Persistence.Dink;

/// <summary>In-memory token, binding, routing and log stores in one object, for tests.</summary>
public sealed class InMemoryDinkIngestStore : IDinkTokenStore, IDinkAccountBindingStore, IDinkRoutingStore, IDinkRequestLog
{
    private string? _tokenHash;
    private readonly Dictionary<string, string> _bindings = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<DinkChannel> _channels = [new(1, "Primary", "", true)];
    private readonly Dictionary<string, int?> _types = new();

    public List<DinkRequestLogEntry> Entries { get; } = [];

    public Task<string?> GetHashAsync(CancellationToken ct = default) => Task.FromResult(_tokenHash);

    public Task SetHashAsync(string hash, ulong rotatedBy, CancellationToken ct = default)
    {
        _tokenHash = hash;
        return Task.CompletedTask;
    }

    public Task<string> BindIfUnseenAsync(string rsn, string accountHash, CancellationToken ct = default)
    {
        _bindings.TryAdd(rsn, accountHash);
        return Task.FromResult(_bindings[rsn]);
    }

    public Task<DinkRouting> GetAsync(CancellationToken ct = default)
        => Task.FromResult(new DinkRouting(
            _channels.ToList(),
            _types.Select(t => new DinkTypeRoute(t.Key, t.Value)).ToList()));

    public Task<int> AddChannelAsync(string name, string webhookUrl, CancellationToken ct = default)
    {
        var id = _channels.Max(c => c.Id) + 1;
        _channels.Add(new DinkChannel(id, name, webhookUrl, false));
        return Task.FromResult(id);
    }

    public Task<bool> UpdateChannelAsync(int id, string name, string webhookUrl, CancellationToken ct = default)
    {
        var index = _channels.FindIndex(c => c.Id == id);

        if (index < 0)
            return Task.FromResult(false);

        _channels[index] = _channels[index] with { Name = name, WebhookUrl = webhookUrl };
        return Task.FromResult(true);
    }

    public Task SetTypeRouteAsync(string type, int? channelId, CancellationToken ct = default)
    {
        _types[type] = channelId;
        return Task.CompletedTask;
    }

    public Task RemoveTypeRouteAsync(string type, CancellationToken ct = default)
    {
        _types.Remove(type);
        return Task.CompletedTask;
    }

    public Task AppendAsync(DinkRequestLogEntry entry, CancellationToken ct = default)
    {
        Entries.Add(entry);
        return Task.CompletedTask;
    }
}
