using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Infrastructure.Security;

namespace RngHelpdesk.Operations.Security;

/// <summary>The format check and store call shared by the member and staff sign-in name handlers.</summary>
internal static class SignInNameChanger
{
    public const string TakenMessage = "That sign-in name is already taken.";

    public static async Task<CommandResult> ChangeAsync(
        ICredentialStore credentialStore,
        ulong userId,
        string newSignInName,
        ulong actingUserId,
        CancellationToken cancellationToken)
    {
        var formatError = SignInNameRules.Validate(newSignInName);

        if (formatError is not null)
            return CommandResult.Fail(formatError);

        var outcome = await credentialStore.ChangeSignInNameAsync(userId, newSignInName, actingUserId, cancellationToken);

        return outcome switch
        {
            SignInNameChangeOutcome.Changed or SignInNameChangeOutcome.Unchanged => CommandResult.Ok(),
            SignInNameChangeOutcome.Taken => CommandResult.Fail(TakenMessage),
            _ => CommandResult.NotFound("This member has no sign-in credentials.")
        };
    }
}
