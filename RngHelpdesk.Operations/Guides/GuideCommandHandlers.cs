using RngHelpdesk.Contracts.Dink;
using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Common.Ranks;
using RngHelpdesk.Contracts.Guides;
using RngHelpdesk.Contracts.Security;
using RngHelpdesk.Infrastructure.Users;
using RngHelpdesk.Operations.Common;

namespace RngHelpdesk.Operations.Guides;

internal static class GuideRules
{
    public static string? CheckName(string name, int max, string what) =>
        name.Length == 0 ? $"The {what} is required."
        : name.Length > max ? $"The {what} can be at most {max} characters."
        : null;

    public static string? CheckBody(string body) =>
        body.Length == 0 ? "The page can't be empty."
        : body.Length > GuideLimits.MaxBodyLength ? $"The text can be at most {GuideLimits.MaxBodyLength:N0} characters."
        : null;

    public static string? CleanSummary(string? summary)
    {
        var s = summary?.Trim();
        return string.IsNullOrEmpty(s) ? null : s.Length > GuideLimits.MaxSummaryLength ? s[..GuideLimits.MaxSummaryLength] : s;
    }
}

public sealed class CreateGuidePageHandler(IUserSummaryReadStore users, IGuideStore store, IRankThresholdProvider thresholds, TimeProvider clock)
    : ICommandHandler<CreateGuidePageCommand, GuidePageView>
{
    public async Task<CommandResult<GuidePageView>> Handle(CreateGuidePageCommand command, CancellationToken cancellationToken = default)
    {
        var access = new GuideAccess(users, store, thresholds);
        if (await access.MemberAsync(command.ActingUserId, cancellationToken) is not { } me)
            return CommandResult<GuidePageView>.Fail(GuideAccess.MembersOnlyError);

        if (!await access.CanEditAsync(me, cancellationToken))
            return CommandResult<GuidePageView>.Fail(GuideAccess.CannotEditError);

        var name = command.Name?.Trim() ?? "";
        var body = command.Body?.Trim() ?? "";
        if ((GuideRules.CheckName(name, GuideLimits.MaxNameLength, "name") ?? GuideRules.CheckBody(body)) is { } invalid)
            return CommandResult<GuidePageView>.Fail(invalid);

        int? sectionId = null;
        if (command.Kind == PageKind.Guide)
        {
            if (command.SectionId is not { } sid || (await store.ListSectionsAsync(cancellationToken)).All(s => s.Id != sid))
                return CommandResult<GuidePageView>.Fail("Choose a section for the guide.");
            sectionId = sid;
        }

        var page = await store.CreatePageAsync(
            name, command.Kind, sectionId, body, command.ActingUserId, GuideRules.CleanSummary(command.Summary), clock.GetUtcNow(), cancellationToken);
        return page is null
            ? CommandResult<GuidePageView>.Fail("A guide or concept with that name already exists.")
            : CommandResult<GuidePageView>.Ok(await access.ViewAsync(page, me, cancellationToken));
    }
}

/// <summary>Saving and reverting share the rank, lock, archive and stale-save checks.</summary>
internal static class GuideSaver
{
    public static async Task<CommandResult<GuidePageView>> SaveAsync(
        GuideAccess access, IGuideStore store, TimeProvider clock, ulong actingUserId, long pageId, int baseVersion,
        Func<GuidePage, Task<(string? Body, string? Error)>> bodyFor, int? sectionId, string? summary, CancellationToken ct)
    {
        if (await access.MemberAsync(actingUserId, ct) is not { } me)
            return CommandResult<GuidePageView>.Fail(GuideAccess.MembersOnlyError);

        if (await store.GetPageAsync(pageId, ct) is not { } page)
            return CommandResult<GuidePageView>.NotFound("That page doesn't exist.");

        if (page.Archived)
            return CommandResult<GuidePageView>.Fail("An archived page can't be edited. Restore it first.");

        if (!GuideAccess.IsStaff(me))
        {
            if (!await access.CanEditAsync(me, ct))
                return CommandResult<GuidePageView>.Fail(GuideAccess.CannotEditError);
            if (page.Locked)
                return CommandResult<GuidePageView>.Fail(GuideAccess.LockedError);
        }

        var (body, error) = await bodyFor(page);
        if (body is null)
            return CommandResult<GuidePageView>.Fail(error!);

        var targetSection = page.Kind == PageKind.Guide ? sectionId ?? page.SectionId : null;
        if (page.Kind == PageKind.Guide && (await store.ListSectionsAsync(ct)).All(s => s.Id != targetSection))
            return CommandResult<GuidePageView>.Fail("Choose a section for the guide.");

        if (await store.TryAddVersionAsync(pageId, baseVersion, body, targetSection, actingUserId, summary, clock.GetUtcNow(), ct) is null)
        {
            var current = (await store.GetPageAsync(pageId, ct))!;
            return CommandResult<GuidePageView>.Conflict(
                "Someone saved this page while you were editing. Their text is shown; your text is kept in the box.",
                await access.ViewAsync(current, me, ct));
        }

        return CommandResult<GuidePageView>.Ok(await access.ViewAsync((await store.GetPageAsync(pageId, ct))!, me, ct));
    }
}

public sealed class SaveGuidePageHandler(IUserSummaryReadStore users, IGuideStore store, IRankThresholdProvider thresholds, TimeProvider clock)
    : ICommandHandler<SaveGuidePageCommand, GuidePageView>
{
    public Task<CommandResult<GuidePageView>> Handle(SaveGuidePageCommand command, CancellationToken cancellationToken = default)
    {
        var body = command.Body?.Trim() ?? "";
        return GuideSaver.SaveAsync(
            new GuideAccess(users, store, thresholds), store, clock, command.ActingUserId, command.PageId, command.BaseVersion,
            _ => Task.FromResult(GuideRules.CheckBody(body) is { } e ? ((string?)null, (string?)e) : (body, null)),
            command.SectionId, GuideRules.CleanSummary(command.Summary), cancellationToken);
    }
}

/// <summary>Saves an earlier version's text as a new version; nothing is ever deleted.</summary>
public sealed class RevertGuidePageHandler(IUserSummaryReadStore users, IGuideStore store, IRankThresholdProvider thresholds, TimeProvider clock)
    : ICommandHandler<RevertGuidePageCommand, GuidePageView>
{
    public Task<CommandResult<GuidePageView>> Handle(RevertGuidePageCommand command, CancellationToken cancellationToken = default) =>
        GuideSaver.SaveAsync(
            new GuideAccess(users, store, thresholds), store, clock, command.ActingUserId, command.PageId, command.BaseVersion,
            async page => await store.GetVersionAsync(page.Id, command.ToVersion, cancellationToken) is { } v
                ? (v.Body, null)
                : (null, "That version doesn't exist."),
            null, $"Reverted to version {command.ToVersion}", cancellationToken);
}

public sealed class SetGuideLockedHandler(IUserSummaryReadStore users, IGuideStore store, IRankThresholdProvider thresholds)
    : ICommandHandler<SetGuideLockedCommand>
{
    public async Task<CommandResult> Handle(SetGuideLockedCommand command, CancellationToken cancellationToken = default)
    {
        if (await new GuideAccess(users, store, thresholds).MemberAsync(command.ActingUserId, cancellationToken) is not { } me || !GuideAccess.IsStaff(me))
            return CommandResult.Fail(GuideAccess.StaffOnlyError);

        if (await store.GetPageAsync(command.PageId, cancellationToken) is null)
            return CommandResult.NotFound("That page doesn't exist.");

        await store.SetLockedAsync(command.PageId, command.Locked, cancellationToken);
        return CommandResult.Ok();
    }
}

public sealed class SetGuideArchivedHandler(IUserSummaryReadStore users, IGuideStore store, IRankThresholdProvider thresholds)
    : ICommandHandler<SetGuideArchivedCommand>
{
    public async Task<CommandResult> Handle(SetGuideArchivedCommand command, CancellationToken cancellationToken = default)
    {
        if (await new GuideAccess(users, store, thresholds).MemberAsync(command.ActingUserId, cancellationToken) is not { } me || !GuideAccess.IsStaff(me))
            return CommandResult.Fail(GuideAccess.StaffOnlyError);

        if (await store.GetPageAsync(command.PageId, cancellationToken) is null)
            return CommandResult.NotFound("That page doesn't exist.");

        await store.SetArchivedAsync(command.PageId, command.Archived, cancellationToken);
        return CommandResult.Ok();
    }
}

public sealed class CreateGuideSectionHandler(IUserSummaryReadStore users, IGuideStore store, IRankThresholdProvider thresholds)
    : ICommandHandler<CreateGuideSectionCommand>
{
    public async Task<CommandResult> Handle(CreateGuideSectionCommand command, CancellationToken cancellationToken = default)
    {
        if (await new GuideAccess(users, store, thresholds).MemberAsync(command.ActingUserId, cancellationToken) is not { } me || !GuideAccess.IsStaff(me))
            return CommandResult.Fail(GuideAccess.StaffOnlyError);

        var name = command.Name?.Trim() ?? "";
        if (GuideRules.CheckName(name, GuideLimits.MaxSectionNameLength, "section name") is { } error)
            return CommandResult.Fail(error);

        return await store.CreateSectionAsync(name, cancellationToken) is null
            ? CommandResult.Fail("A section with that name already exists.")
            : CommandResult.Ok();
    }
}

public sealed class RenameGuideSectionHandler(IUserSummaryReadStore users, IGuideStore store, IRankThresholdProvider thresholds)
    : ICommandHandler<RenameGuideSectionCommand>
{
    public async Task<CommandResult> Handle(RenameGuideSectionCommand command, CancellationToken cancellationToken = default)
    {
        if (await new GuideAccess(users, store, thresholds).MemberAsync(command.ActingUserId, cancellationToken) is not { } me || !GuideAccess.IsStaff(me))
            return CommandResult.Fail(GuideAccess.StaffOnlyError);

        var name = command.Name?.Trim() ?? "";
        if (GuideRules.CheckName(name, GuideLimits.MaxSectionNameLength, "section name") is { } error)
            return CommandResult.Fail(error);

        if ((await store.ListSectionsAsync(cancellationToken)).All(s => s.Id != command.SectionId))
            return CommandResult.NotFound("That section doesn't exist.");

        return await store.RenameSectionAsync(command.SectionId, name, cancellationToken)
            ? CommandResult.Ok()
            : CommandResult.Fail("A section with that name already exists.");
    }
}

public sealed class ReorderGuideSectionsHandler(IUserSummaryReadStore users, IGuideStore store, IRankThresholdProvider thresholds)
    : ICommandHandler<ReorderGuideSectionsCommand>
{
    public async Task<CommandResult> Handle(ReorderGuideSectionsCommand command, CancellationToken cancellationToken = default)
    {
        if (await new GuideAccess(users, store, thresholds).MemberAsync(command.ActingUserId, cancellationToken) is not { } me || !GuideAccess.IsStaff(me))
            return CommandResult.Fail(GuideAccess.StaffOnlyError);

        var existing = (await store.ListSectionsAsync(cancellationToken)).Select(s => s.Id).Order().ToList();
        if (!command.SectionIds.Order().SequenceEqual(existing))
            return CommandResult.Fail("The order must list every section once.");

        await store.ReorderSectionsAsync(command.SectionIds, cancellationToken);
        return CommandResult.Ok();
    }
}

public sealed class DeleteGuideSectionHandler(IUserSummaryReadStore users, IGuideStore store, IRankThresholdProvider thresholds)
    : ICommandHandler<DeleteGuideSectionCommand>
{
    public async Task<CommandResult> Handle(DeleteGuideSectionCommand command, CancellationToken cancellationToken = default)
    {
        if (await new GuideAccess(users, store, thresholds).MemberAsync(command.ActingUserId, cancellationToken) is not { } me || !GuideAccess.IsStaff(me))
            return CommandResult.Fail(GuideAccess.StaffOnlyError);

        if ((await store.ListSectionsAsync(cancellationToken)).All(s => s.Id != command.SectionId))
            return CommandResult.NotFound("That section doesn't exist.");

        return await store.DeleteSectionIfEmptyAsync(command.SectionId, cancellationToken)
            ? CommandResult.Ok()
            : CommandResult.Fail("Only an empty section can be deleted. Move or archive its guides first.");
    }
}

public sealed class SetGuideMinimumRankHandler(IUserSummaryReadStore users, IGuideStore store, IRankThresholdProvider thresholds, TimeProvider clock)
    : ICommandHandler<SetGuideMinimumRankCommand>
{
    public async Task<CommandResult> Handle(SetGuideMinimumRankCommand command, CancellationToken cancellationToken = default)
    {
        if (await new GuideAccess(users, store, thresholds).MemberAsync(command.ActingUserId, cancellationToken) is not { } me || !me.AppRole.HasOwnerAccess())
            return CommandResult.Fail("Only the Owner can change the guide settings.");

        if ((await thresholds.GetThresholdsAsync(cancellationToken)).All(t => t.IsStaff || t.Rank.Id != command.RankId))
            return CommandResult.Fail("That isn't a point rank.");

        await store.SetMinimumRankIdAsync(command.RankId, command.ActingUserId, clock.GetUtcNow(), cancellationToken);
        return CommandResult.Ok();
    }
}

public sealed class SetDisplayNameHandler(IUserSummaryReadStore users, IGuideStore store)
    : ICommandHandler<SetDisplayNameCommand>
{
    public async Task<CommandResult> Handle(SetDisplayNameCommand command, CancellationToken cancellationToken = default)
    {
        if (await users.GetByIdAsync(command.ActingUserId, cancellationToken) is not { IsActive: true } me)
            return CommandResult.Fail(GuideAccess.MembersOnlyError);

        var rsn = me.RunescapeAccounts.FirstOrDefault(a => string.Equals(a.Username, command.Name?.Trim(), StringComparison.OrdinalIgnoreCase));
        if (rsn is null)
            return CommandResult.Fail("Your display name must be one of your linked RSNs.");

        await store.SetDisplayNameAsync(command.ActingUserId, rsn.Username, cancellationToken);
        return CommandResult.Ok();
    }
}

/// <summary>Any member who may edit guides teaches a name-to-icon link; it then shows for everyone.</summary>
public sealed class SaveGuideItemLinkHandler(
    IUserSummaryReadStore users, IGuideStore store, IRankThresholdProvider thresholds, IItemIconStore icons, TimeProvider clock)
    : ICommandHandler<SaveGuideItemLinkCommand>
{
    public async Task<CommandResult> Handle(SaveGuideItemLinkCommand command, CancellationToken cancellationToken = default)
    {
        var access = new GuideAccess(users, store, thresholds);
        if (await access.MemberAsync(command.ActingUserId, cancellationToken) is not { } me)
            return CommandResult.Fail(GuideAccess.MembersOnlyError);

        if (!await access.CanEditAsync(me, cancellationToken))
            return CommandResult.Fail(GuideAccess.CannotEditError);

        var name = (command.Name ?? "").Trim();
        if (name.Length < 2 || name.Length > GuideLimits.MaxItemLinkNameLength || name.Any(char.IsControl))
            return CommandResult.Fail($"A name is 2 to {GuideLimits.MaxItemLinkNameLength} characters on one line.");

        if (!await icons.ExistsAsync(command.ItemId, cancellationToken))
            return CommandResult.Fail("Pick an item from the search first.");

        await store.SaveItemLinkAsync(name, command.ItemId, command.ActingUserId, clock.GetUtcNow(), cancellationToken);
        return CommandResult.Ok();
    }
}

/// <summary>Staff remove a taught link.</summary>
public sealed class DeleteGuideItemLinkHandler(IUserSummaryReadStore users, IGuideStore store, IRankThresholdProvider thresholds)
    : ICommandHandler<DeleteGuideItemLinkCommand>
{
    public async Task<CommandResult> Handle(DeleteGuideItemLinkCommand command, CancellationToken cancellationToken = default)
    {
        if (await new GuideAccess(users, store, thresholds).MemberAsync(command.ActingUserId, cancellationToken) is not { } me || !GuideAccess.IsStaff(me))
            return CommandResult.Fail(GuideAccess.StaffOnlyError);

        return await store.DeleteItemLinkAsync(command.Name ?? "", cancellationToken)
            ? CommandResult.Ok()
            : CommandResult.NotFound("That link doesn't exist.");
    }
}
