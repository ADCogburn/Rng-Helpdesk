using Microsoft.Extensions.Logging;
using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Newsletters;
using RngHelpdesk.Contracts.Security;
using RngHelpdesk.Infrastructure.Users;
using RngHelpdesk.Operations.Common;

namespace RngHelpdesk.Operations.Newsletters;

internal static class NewsletterAccess
{
    public const string OwnerOnlyError = "Only the Owner can use the newsletter.";

    public static async Task<bool> IsOwnerLevelAsync(IUserSummaryReadStore users, ulong id, CancellationToken ct) =>
        await users.GetByIdAsync(id, ct) is { } actor && actor.AppRole.HasOwnerAccess();

    public static NewsletterView ToView(Newsletter n, string? postedBy) =>
        new(n.Month, n.Title, n.Body, n.Status, n.CreatedUtc, n.EditedUtc, n.PostedUtc, postedBy);
}

public sealed class GetNewslettersHandler(INewsletterStore store, INewsletterPoster poster, IUserSummaryReadStore users)
    : IQueryHandler<GetNewslettersQuery, NewslettersView>
{
    public async Task<QueryResult<NewslettersView>> Handle(GetNewslettersQuery query, CancellationToken cancellationToken = default)
    {
        if (!await NewsletterAccess.IsOwnerLevelAsync(users, query.ActingUserId, cancellationToken))
            return QueryResult<NewslettersView>.Fail(NewsletterAccess.OwnerOnlyError);

        var items = (await store.ListAsync(cancellationToken))
            .Select(n => new NewsletterSummaryView(n.Month, n.Title, n.Status, n.PostedUtc)).ToList();
        return QueryResult<NewslettersView>.Ok(new NewslettersView(poster.IsConfigured, items));
    }
}

public sealed class GetNewsletterHandler(INewsletterStore store, IUserSummaryReadStore users)
    : IQueryHandler<GetNewsletterQuery, NewsletterView>
{
    public async Task<QueryResult<NewsletterView>> Handle(GetNewsletterQuery query, CancellationToken cancellationToken = default)
    {
        if (!await NewsletterAccess.IsOwnerLevelAsync(users, query.ActingUserId, cancellationToken))
            return QueryResult<NewsletterView>.Fail(NewsletterAccess.OwnerOnlyError);

        if (await store.GetAsync(query.Month, cancellationToken) is not { } n)
            return QueryResult<NewsletterView>.NotFound("There is no newsletter for that month.");

        string? by = null;
        if (n.PostedBy is { } id && await users.GetByIdAsync(id, cancellationToken) is { } poster)
            by = poster.DiscordAccount.Username;

        return QueryResult<NewsletterView>.Ok(NewsletterAccess.ToView(n, by));
    }
}

public sealed class SaveNewsletterHandler(INewsletterStore store, IUserSummaryReadStore users, TimeProvider clock)
    : ICommandHandler<SaveNewsletterCommand>
{
    public async Task<CommandResult> Handle(SaveNewsletterCommand command, CancellationToken cancellationToken = default)
    {
        if (!await NewsletterAccess.IsOwnerLevelAsync(users, command.ActingUserId, cancellationToken))
            return CommandResult.Fail(NewsletterAccess.OwnerOnlyError);

        var title = command.Title?.Trim() ?? "";
        var body = command.Body?.Trim() ?? "";

        if (title.Length == 0)
            return CommandResult.Fail("The title is required.");

        if (title.Length > Newsletter.MaxTitleLength)
            return CommandResult.Fail($"The title can be at most {Newsletter.MaxTitleLength} characters.");

        if (body.Length > Newsletter.MaxStoredLength)
            return CommandResult.Fail($"The text can be at most {Newsletter.MaxStoredLength} characters.");

        if (await store.GetAsync(command.Month, cancellationToken) is not { } existing)
            return CommandResult.NotFound("There is no newsletter for that month.");

        if (existing.Status != NewsletterStatus.Draft)
            return CommandResult.Fail("A posted newsletter can't be changed.");

        return await store.UpdateDraftAsync(command.Month, title, body, clock.GetUtcNow(), cancellationToken)
            ? CommandResult.Ok()
            : CommandResult.Fail("A posted newsletter can't be changed.");
    }
}

public sealed class PostNewsletterHandler(
    INewsletterStore store, INewsletterPoster poster, IUserSummaryReadStore users, TimeProvider clock, ILogger<PostNewsletterHandler> logger)
    : ICommandHandler<PostNewsletterCommand>
{
    public async Task<CommandResult> Handle(PostNewsletterCommand command, CancellationToken cancellationToken = default)
    {
        if (!await NewsletterAccess.IsOwnerLevelAsync(users, command.ActingUserId, cancellationToken))
            return CommandResult.Fail(NewsletterAccess.OwnerOnlyError);

        if (!poster.IsConfigured)
            return CommandResult.Fail("No news channel is set up, so nothing can be posted.");

        if (await store.GetAsync(command.Month, cancellationToken) is not { } n)
            return CommandResult.NotFound("There is no newsletter for that month.");

        if (n.Status != NewsletterStatus.Draft)
            return CommandResult.Fail("This newsletter was already posted.");

        if (string.IsNullOrWhiteSpace(n.Body))
            return CommandResult.Fail("The text is empty.");

        if (n.Body.Length > Newsletter.MaxPostLength)
            return CommandResult.Fail(
                $"The text is {n.Body.Length:N0} characters; Discord allows at most {Newsletter.MaxPostLength:N0} in one post. Shorten it and submit again.");

        string messageId;
        try
        {
            messageId = await poster.PostAsync(n.Title, n.Body, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // It stays a draft, so submit can be retried.
            logger.LogWarning(ex, "Posting the {Month:yyyy-MM} newsletter to Discord failed.", n.Month);
            return CommandResult.Fail("Discord did not accept the post, so the newsletter is still a draft. Try again.");
        }

        if (!await store.MarkPostedAsync(command.Month, command.ActingUserId, messageId, clock.GetUtcNow(), cancellationToken))
            logger.LogError("The {Month:yyyy-MM} newsletter was posted (message {MessageId}) but could not be marked posted.", n.Month, messageId);

        return CommandResult.Ok();
    }
}
