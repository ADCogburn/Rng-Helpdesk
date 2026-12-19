using RngHelpdesk.Contracts.Dink;

namespace RngHelpdesk.Infrastructure.Persistence.Dink;

/// <summary>In-memory NPC image store, for tests.</summary>
public sealed class InMemoryNpcImageStore : INpcImageStore
{
    private readonly Dictionary<string, NpcImage> _images = [];

    public Task<NpcImage?> GetAsync(string key, CancellationToken ct = default) => Task.FromResult(_images.GetValueOrDefault(key));

    public Task<IReadOnlySet<string>> GetStoredKeysAsync(IReadOnlyCollection<string> keys, CancellationToken ct = default)
        => Task.FromResult<IReadOnlySet<string>>(keys.Where(_images.ContainsKey).ToHashSet());

    public Task SaveAsync(string key, NpcImage image, CancellationToken ct = default)
    {
        _images.TryAdd(key, image);
        return Task.CompletedTask;
    }
}
