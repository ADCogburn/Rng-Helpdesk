using RngHelpdesk.Contracts.Applications;

namespace RngHelpdesk.Infrastructure.Persistence.Discord;

/// <summary>In-memory application store, for tests.</summary>
public sealed class InMemoryApplicationStore : IApplicationStore
{
    private readonly List<ClanApplication> _applications = [];

    public IReadOnlyList<ClanApplication> All => _applications;

    public Task<bool> HasPendingAsync(ulong discordId, CancellationToken ct = default) =>
        Task.FromResult(_applications.Any(a => a.DiscordId == discordId && a.Status == ApplicationStatus.Pending));

    public Task<ClanApplication?> AddPendingAsync(NewApplication application, CancellationToken ct = default)
    {
        if (_applications.Any(a => a.DiscordId == application.DiscordId && a.Status == ApplicationStatus.Pending))
            return Task.FromResult<ClanApplication?>(null);

        var added = new ClanApplication(_applications.Count + 1, application.DiscordId, application.DiscordUsername,
            application.Rsns, application.FavoriteBoss, application.Interests, application.HowFound, ApplicationStatus.Pending);
        _applications.Add(added);
        return Task.FromResult<ClanApplication?>(added);
    }

    public Task<ClanApplication?> GetAsync(long id, CancellationToken ct = default) =>
        Task.FromResult(_applications.FirstOrDefault(a => a.Id == id));

    public Task<bool> TryDecideAsync(long id, ApplicationStatus status, ulong decidedBy, CancellationToken ct = default)
    {
        var index = _applications.FindIndex(a => a.Id == id && a.Status == ApplicationStatus.Pending);
        if (index < 0) return Task.FromResult(false);
        _applications[index] = _applications[index] with { Status = status };
        return Task.FromResult(true);
    }

    public Task DeletePendingAsync(long id, CancellationToken ct = default)
    {
        _applications.RemoveAll(a => a.Id == id && a.Status == ApplicationStatus.Pending);
        return Task.CompletedTask;
    }
}
