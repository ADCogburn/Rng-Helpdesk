using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Dink;
using RngHelpdesk.Infrastructure.Users;
using RngHelpdesk.Operations.Common;

namespace RngHelpdesk.Operations.Dink;

public sealed class GetDinkRoutingHandler(IDinkRoutingStore store, IUserSummaryReadStore users)
    : IQueryHandler<GetDinkRoutingQuery, GetDinkRoutingResponse>
{
    public async Task<QueryResult<GetDinkRoutingResponse>> Handle(GetDinkRoutingQuery query, CancellationToken cancellationToken = default)
    {
        if (!await DinkOwnerCheck.IsOwnerLevelAsync(users, query.ActingUserId, cancellationToken))
            return QueryResult<GetDinkRoutingResponse>.Fail(DinkOwnerCheck.OwnerOnlyError);

        var webhooks = await store.GetWebhooksAsync(cancellationToken);

        var types = DinkTypes.All.Select(t =>
        {
            webhooks.TryGetValue(t.Key, out var url);
            return new DinkTypeWebhookView(t.Key, t.Label, !string.IsNullOrWhiteSpace(url), DiscordWebhookUrl.Mask(url));
        }).ToList();

        return QueryResult<GetDinkRoutingResponse>.Ok(new GetDinkRoutingResponse(types));
    }
}
