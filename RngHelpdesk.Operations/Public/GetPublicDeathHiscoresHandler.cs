using System.Text.Json;
using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Dink;
using RngHelpdesk.Contracts.Public;
using RngHelpdesk.Infrastructure.Users;
using RngHelpdesk.Operations.Common;

namespace RngHelpdesk.Operations.Public;

/// <summary>
/// The month's top <see cref="GetPublicDeathHiscoresQuery.Count"/> members by number of accepted DEATH requests (calendar month, UTC).
/// A member's RSNs count as one member; an unlinked RSN counts on its own. Equal counts go to whoever reached that count first.
/// Each entry names the member's most frequent known killer (player killers together as <see cref="PvpKillerName"/>), reached first on a tie.
/// </summary>
public sealed class GetPublicDeathHiscoresHandler(
    IDinkDeathStore deaths, INpcImageStore images, INpcImageFetcher fetcher, IUserSummaryReadStore users, TimeProvider clock)
    : IQueryHandler<GetPublicDeathHiscoresQuery, GetPublicDeathHiscoresResponse>
{
    public const string PvpKillerName = "Pete Kayer";

    private sealed record Death(long Id, DateTimeOffset At, string Rsn, string? KillerKey, string? KillerName);

    public async Task<QueryResult<GetPublicDeathHiscoresResponse>> Handle(
        GetPublicDeathHiscoresQuery query, CancellationToken cancellationToken = default)
    {
        var (start, end) = MonthWindow.Of(query.Month ?? clock.GetUtcNow());
        var inMonth = await deaths.GetDeathsInRangeAsync(start, end, cancellationToken);

        var byMember = new Dictionary<string, (UserSummaryReadModel? User, List<Death> Deaths)>();

        foreach (var item in inMonth)
        {
            var user = await users.GetByRunescapeUsernameAsync(item.Rsn, cancellationToken);
            var key = user is null ? "rsn:" + item.Rsn.ToLowerInvariant() : "id:" + user.UserId;
            var (killerKey, killerName) = ParseKiller(item.PayloadJson);

            if (!byMember.TryGetValue(key, out var entry))
                byMember[key] = entry = (user, []);

            entry.Deaths.Add(new Death(item.Id, item.ReceivedUtc, item.Rsn, killerKey, killerName));
        }

        var top = byMember.Values
            .Select(m => (m.User, Ordered: m.Deaths.OrderBy(d => d.At).ThenBy(d => d.Id).ToList()))
            .OrderByDescending(m => m.Ordered.Count)
            .ThenBy(m => m.Ordered[^1].At).ThenBy(m => m.Ordered[^1].Id)
            .Take(GetPublicDeathHiscoresQuery.Count)
            .Select(m => (m.User, m.Ordered, Killer: TopKiller(m.Ordered)))
            .ToList();

        var imageKeys = top.Where(x => x.Killer is not null).Select(x => NpcKey.For(x.Killer!.Value.Name)).Distinct().ToList();
        var stored = await images.GetStoredKeysAsync(imageKeys, cancellationToken);
        await Task.WhenAll(imageKeys.Where(k => !stored.Contains(k)).Select(k => TryStoreAsync(k, top, cancellationToken)));
        stored = await images.GetStoredKeysAsync(imageKeys, cancellationToken);

        return QueryResult<GetPublicDeathHiscoresResponse>.Ok(new GetPublicDeathHiscoresResponse
        {
            MonthStartUtc = start,
            Entries = top.Select(x => new PublicDeathHiscoreItem(
                x.Ordered[^1].Rsn,
                x.User is { IsActive: true } ? x.User.Rank : null,
                x.Ordered.Count,
                x.Killer is { } k
                    ? new PublicTopKiller(k.Name, ImageUrl(k.Name, stored), k.Deaths)
                    : null)).ToList()
        });
    }

    private async Task TryStoreAsync(
        string key, IEnumerable<(UserSummaryReadModel? User, List<Death> Ordered, (string Name, int Deaths)? Killer)> top, CancellationToken ct)
    {
        try
        {
            var name = top.Where(x => x.Killer is not null && NpcKey.For(x.Killer.Value.Name) == key).Select(x => x.Killer!.Value.Name).First();

            if (await fetcher.FetchAsync(name, ct) is { } image)
                await images.SaveAsync(key, image, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            CommandHandler.OnUnexpectedException?.Invoke(ex);
        }
    }

    private static string ImageUrl(string name, IReadOnlySet<string> stored)
    {
        var key = NpcKey.For(name);
        return stored.Contains(key)
            ? $"/public/npcs/{Uri.EscapeDataString(key)}/image"
            : NpcKey.WikiUrl(name);
    }

    /// <summary>The most frequent known killer; deaths with no named killer are ignored. A tie goes to the killer whose count was reached first.</summary>
    private static (string Name, int Deaths)? TopKiller(List<Death> ordered)
    {
        var groups = ordered
            .Where(d => d.KillerKey is not null)
            .GroupBy(d => d.KillerKey!)
            .Select(g => (Count: g.Count(), Reached: g.Last(), Name: g.First().KillerName!))
            .OrderByDescending(g => g.Count).ThenBy(g => g.Reached.At).ThenBy(g => g.Reached.Id)
            .ToList();

        return groups.Count == 0 ? null : (groups[0].Name, groups[0].Count);
    }

    /// <summary>Reads <c>extra.isPvp</c>, <c>extra.killerNpcId</c> and <c>extra.killerName</c> from a DEATH payload.</summary>
    public static (string? Key, string? Name) ParseKiller(string? payloadJson)
    {
        if (string.IsNullOrWhiteSpace(payloadJson))
            return (null, null);

        try
        {
            using var doc = JsonDocument.Parse(payloadJson);

            if (doc.RootElement.ValueKind != JsonValueKind.Object
                || !doc.RootElement.TryGetProperty("extra", out var extra) || extra.ValueKind != JsonValueKind.Object)
                return (null, null);

            if (extra.TryGetProperty("isPvp", out var pvp) && pvp.ValueKind == JsonValueKind.True)
                return ("pvp", PvpKillerName);

            var name = extra.TryGetProperty("killerName", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString()?.Trim() : null;

            if (string.IsNullOrEmpty(name))
                return (null, null);

            var hasId = extra.TryGetProperty("killerNpcId", out var id) && id.ValueKind == JsonValueKind.Number
                && id.TryGetInt64(out var npcId) && npcId > 0;

            return (hasId ? "npc:" + id.GetInt64() : "name:" + name.ToLowerInvariant(), name);
        }
        catch (JsonException)
        {
            return (null, null);
        }
    }
}

public sealed class GetNpcImageHandler(INpcImageStore images) : IQueryHandler<GetNpcImageQuery, GetNpcImageResponse>
{
    public async Task<QueryResult<GetNpcImageResponse>> Handle(GetNpcImageQuery query, CancellationToken cancellationToken = default)
    {
        var image = await images.GetAsync(query.Key.Trim().ToLowerInvariant(), cancellationToken);

        return image is null
            ? QueryResult<GetNpcImageResponse>.NotFound($"No image stored for '{query.Key}'.")
            : QueryResult<GetNpcImageResponse>.Ok(new GetNpcImageResponse(image.Content, image.ContentType));
    }
}

/// <summary>How an NPC is keyed in <c>dink.npc_images</c>: its lower-cased name.</summary>
public static class NpcKey
{
    public static string For(string name) => name.Trim().ToLowerInvariant();

    /// <summary>The wiki's image for an NPC: first letter of each word capitalised, spaces as underscores.</summary>
    public static string WikiUrl(string name)
    {
        var file = string.Join('_', name.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return $"https://oldschool.runescape.wiki/images/{Uri.EscapeDataString(file)}.png";
    }
}
