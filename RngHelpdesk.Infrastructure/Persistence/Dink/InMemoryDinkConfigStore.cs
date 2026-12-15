using RngHelpdesk.Contracts.Dink;

namespace RngHelpdesk.Infrastructure.Persistence.Dink;

public sealed class InMemoryDinkConfigStore : IDinkConfigStore
{
    private string? _json;

    public Task<string?> GetAsync(CancellationToken ct = default) => Task.FromResult(_json);

    public Task SaveAsync(string json, ulong savedBy, CancellationToken ct = default)
    {
        _json = json;
        return Task.CompletedTask;
    }
}
