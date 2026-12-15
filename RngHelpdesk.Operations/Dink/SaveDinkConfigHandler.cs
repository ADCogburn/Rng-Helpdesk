using System.Text.Json;
using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Dink;
using RngHelpdesk.Contracts.Security;
using RngHelpdesk.Infrastructure.Users;
using RngHelpdesk.Operations.Common;

namespace RngHelpdesk.Operations.Dink;

public sealed class SaveDinkConfigHandler(
    IDinkConfigStore store,
    IUserSummaryReadStore userSummaryReadStore) : ICommandHandler<SaveDinkConfigCommand>
{
    public const int MaxLength = 256 * 1024;

    public const string OwnerOnlyError = "Only the Owner can edit the Dink config.";

    public async Task<CommandResult> Handle(SaveDinkConfigCommand command, CancellationToken cancellationToken = default)
    {
        var actor = await userSummaryReadStore.GetByIdAsync(command.ActingUserId, cancellationToken);

        if (actor is null || !actor.AppRole.HasOwnerAccess())
            return CommandResult.Fail(OwnerOnlyError);

        if (string.IsNullOrWhiteSpace(command.Json))
            return CommandResult.Fail("The config cannot be empty.");

        if (command.Json.Length > MaxLength)
            return CommandResult.Fail($"The config cannot be longer than {MaxLength} characters.");

        try
        {
            using var _ = JsonDocument.Parse(command.Json);
        }
        catch (JsonException ex)
        {
            return CommandResult.Fail($"The config is not valid JSON: {ex.Message}");
        }

        return await CommandHandler.ExecuteAsync(
            () => store.SaveAsync(command.Json, command.ActingUserId, cancellationToken));
    }
}
