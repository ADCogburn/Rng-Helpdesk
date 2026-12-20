using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Points;
using RngHelpdesk.Contracts.Security;
using RngHelpdesk.Infrastructure.Users;
using RngHelpdesk.Operations.Common;

namespace RngHelpdesk.Operations.Points;

public sealed class GetActivityPointsSettingsHandler(IActivityPointsStore store, IUserSummaryReadStore users)
    : IQueryHandler<GetActivityPointsSettingsQuery, ActivityPointsSettingsView>
{
    public const string OwnerOnlyError = "Only the Owner can see the activity points settings.";

    public async Task<QueryResult<ActivityPointsSettingsView>> Handle(GetActivityPointsSettingsQuery query, CancellationToken cancellationToken = default)
    {
        var actor = await users.GetByIdAsync(query.ActingUserId, cancellationToken);
        if (actor is null || !actor.AppRole.HasOwnerAccess())
            return QueryResult<ActivityPointsSettingsView>.Fail(OwnerOnlyError);

        var settings = await store.GetSettingsAsync(cancellationToken);
        string? by = null;
        if (settings.UpdatedBy is { } id && await users.GetByIdAsync(id, cancellationToken) is { } editor)
            by = editor.DiscordAccount.Username;

        return QueryResult<ActivityPointsSettingsView>.Ok(
            new ActivityPointsSettingsView(settings.MinimumXp, settings.Points, by, settings.UpdatedUtc));
    }
}

public sealed class SaveActivityPointsSettingsHandler(IActivityPointsStore store, IUserSummaryReadStore users)
    : ICommandHandler<SaveActivityPointsSettingsCommand>
{
    public const string OwnerOnlyError = "Only the Owner can edit the activity points settings.";

    public async Task<CommandResult> Handle(SaveActivityPointsSettingsCommand command, CancellationToken cancellationToken = default)
    {
        var actor = await users.GetByIdAsync(command.ActingUserId, cancellationToken);
        if (actor is null || !actor.AppRole.HasOwnerAccess())
            return CommandResult.Fail(OwnerOnlyError);

        if (command.MinimumXp < 1)
            return CommandResult.Fail("The minimum experience must be at least 1.");

        if (command.Points < 1)
            return CommandResult.Fail("The points must be at least 1.");

        return await CommandHandler.ExecuteAsync(
            () => store.SaveSettingsAsync(command.MinimumXp, command.Points, command.ActingUserId, cancellationToken));
    }
}
