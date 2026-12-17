using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Dink;
using RngHelpdesk.Contracts.Public;
using RngHelpdesk.Operations.Common;

namespace RngHelpdesk.Operations.Public;

public sealed class GetItemIconHandler(IItemIconStore icons) : IQueryHandler<GetItemIconQuery, GetItemIconResponse>
{
    public async Task<QueryResult<GetItemIconResponse>> Handle(GetItemIconQuery query, CancellationToken cancellationToken = default)
    {
        var icon = await icons.GetAsync(query.ItemId, cancellationToken);

        return icon is null
            ? QueryResult<GetItemIconResponse>.NotFound($"No icon stored for item {query.ItemId}.")
            : QueryResult<GetItemIconResponse>.Ok(new GetItemIconResponse(icon.Content, icon.ContentType));
    }
}
