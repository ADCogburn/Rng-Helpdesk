using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Dink;
using RngHelpdesk.Infrastructure.Users;
using RngHelpdesk.Operations.Common;

namespace RngHelpdesk.Operations.Dink;

public sealed class GetDinkTokenStatusHandler(IDinkTokenStore store, IUserSummaryReadStore users)
    : IQueryHandler<GetDinkTokenStatusQuery, GetDinkTokenStatusResponse>
{
    public async Task<QueryResult<GetDinkTokenStatusResponse>> Handle(GetDinkTokenStatusQuery query, CancellationToken cancellationToken = default)
    {
        if (!await DinkOwnerCheck.IsOwnerLevelAsync(users, query.ActingUserId, cancellationToken))
            return QueryResult<GetDinkTokenStatusResponse>.Fail(DinkOwnerCheck.OwnerOnlyError);

        var rotated = await store.GetRotatedUtcAsync(cancellationToken);
        return QueryResult<GetDinkTokenStatusResponse>.Ok(new GetDinkTokenStatusResponse(rotated is not null, rotated));
    }
}

public sealed class GetDinkLogHandler(IDinkRequestLog log, IUserSummaryReadStore users)
    : IQueryHandler<GetDinkLogQuery, GetDinkLogResponse>
{
    public const int MaxPageSize = 100;

    public async Task<QueryResult<GetDinkLogResponse>> Handle(GetDinkLogQuery query, CancellationToken cancellationToken = default)
    {
        if (!await DinkOwnerCheck.IsOwnerLevelAsync(users, query.ActingUserId, cancellationToken))
            return QueryResult<GetDinkLogResponse>.Fail(DinkOwnerCheck.OwnerOnlyError);

        var page = Math.Max(1, query.Page);
        var size = Math.Clamp(query.PageSize, 1, MaxPageSize);
        var (items, total) = await log.QueryAsync(query.Filter, page, size, cancellationToken);

        return QueryResult<GetDinkLogResponse>.Ok(new GetDinkLogResponse(items, page, size, total));
    }
}
