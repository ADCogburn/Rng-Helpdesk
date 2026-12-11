using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Security;
using RngHelpdesk.Infrastructure.Security;
using RngHelpdesk.Infrastructure.Users;
using RngHelpdesk.Operations.Common;

namespace RngHelpdesk.Operations.Admin;

/// <summary>A member's sign-in name and its change history, for staff.</summary>
public sealed class GetMemberSignInNameHandler(
    ICredentialStore credentialStore,
    IUserSummaryReadStore userSummaryReadStore) : IQueryHandler<GetMemberSignInNameQuery, GetMemberSignInNameResponse>
{
    public async Task<QueryResult<GetMemberSignInNameResponse>> Handle(GetMemberSignInNameQuery query, CancellationToken cancellationToken = default)
    {
        if (await userSummaryReadStore.GetByIdAsync(query.UserId, cancellationToken) is null)
            return QueryResult<GetMemberSignInNameResponse>.NotFound("User not found.");

        var signInName = await credentialStore.GetSignInNameAsync(query.UserId, cancellationToken);

        if (signInName is null)
            return QueryResult<GetMemberSignInNameResponse>.NotFound("This member has no sign-in credentials.");

        var changes = await credentialStore.GetSignInNameHistoryAsync(query.UserId, cancellationToken);
        var history = new List<SignInNameChangeItem>(changes.Count);

        foreach (var change in changes)
        {
            var changedBy = await userSummaryReadStore.GetByIdAsync(change.ChangedByUserId, cancellationToken);

            history.Add(new SignInNameChangeItem
            {
                OldSignInName = change.OldSignInName,
                NewSignInName = change.NewSignInName,
                ChangedByUserId = change.ChangedByUserId,
                ChangedByName = changedBy?.DiscordAccount.Username,
                ChangedAt = change.ChangedAt
            });
        }

        return QueryResult<GetMemberSignInNameResponse>.Ok(new GetMemberSignInNameResponse
        {
            UserId = query.UserId,
            SignInName = signInName,
            History = history
        });
    }
}
