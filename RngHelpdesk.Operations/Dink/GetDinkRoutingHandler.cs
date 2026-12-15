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
        return QueryResult<GetDinkRoutingResponse>.Ok(new GetDinkRoutingResponse(routing.Channels, routing.Types));
    }
}
