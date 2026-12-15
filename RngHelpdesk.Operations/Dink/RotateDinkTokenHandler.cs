using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Dink;
using RngHelpdesk.Infrastructure.Users;
using RngHelpdesk.Operations.Common;

namespace RngHelpdesk.Operations.Dink;

public sealed class RotateDinkTokenHandler(IDinkTokenStore store, IUserSummaryReadStore users)
    : ICommandHandler<RotateDinkTokenCommand, RotateDinkTokenResponse>
{
    public async Task<CommandResult<RotateDinkTokenResponse>> Handle(RotateDinkTokenCommand command, CancellationToken cancellationToken = default)
    {
        if (!await DinkOwnerCheck.IsOwnerLevelAsync(users, command.ActingUserId, cancellationToken))
            return CommandResult<RotateDinkTokenResponse>.Fail(DinkOwnerCheck.OwnerOnlyError);

        var token = Base64UrlToken(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));

        try
        {
            await store.SetHashAsync(DinkTokenHash.Compute(token), command.ActingUserId, cancellationToken);
        }
        catch (Exception ex)
        {
            CommandHandler.OnUnexpectedException?.Invoke(ex);
            return CommandResult<RotateDinkTokenResponse>.Fail("Could not rotate the token.");
        }

        return CommandResult<RotateDinkTokenResponse>.Ok(new RotateDinkTokenResponse(token));
    }

    private static string Base64UrlToken(byte[] bytes)
        => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}

public static class DinkTokenHash
{
    public static string Compute(string token)
        => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(token)));
}
