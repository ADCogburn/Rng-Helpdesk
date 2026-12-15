using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Dink;
using RngHelpdesk.Operations.Common;

namespace RngHelpdesk.Operations.Dink;

public sealed class GetDinkConfigHandler(IDinkConfigStore store) : IQueryHandler<GetDinkConfigQuery, GetDinkConfigResponse>
{
    public async Task<QueryResult<GetDinkConfigResponse>> Handle(GetDinkConfigQuery query, CancellationToken cancellationToken = default)
    {
        var json = await store.GetAsync(cancellationToken);

        return QueryResult<GetDinkConfigResponse>.Ok(new GetDinkConfigResponse(json ?? "{}"));
    }
}
