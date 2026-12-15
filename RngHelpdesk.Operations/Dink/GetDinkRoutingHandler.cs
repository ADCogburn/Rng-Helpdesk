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

        var routing = await store.GetAsync(cancellationToken);

        var primary = new DinkPrimaryWebhookView(
            !string.IsNullOrWhiteSpace(routing.PrimaryWebhook), DiscordWebhookUrl.Mask(routing.PrimaryWebhook));

        var types = DinkTypes.All.Select(t =>
        {
            routing.Types.TryGetValue(t.Key, out var route);
            var url = route?.WebhookUrl;
            return new DinkTypeWebhookView(
                t.Key, t.Label, !string.IsNullOrWhiteSpace(url), DiscordWebhookUrl.Mask(url), route?.Drop ?? false);
        }).ToList();

        return QueryResult<GetDinkRoutingResponse>.Ok(new GetDinkRoutingResponse(primary, types));
    }
}
