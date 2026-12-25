using Microsoft.Extensions.DependencyInjection;
using Moderato.Auditing.Abstractions;
using Moderato.Auditing.Primitives;
using Moderato.Authorization;
using Moderato.Contracts;
using Moderato.Modules.Platform.Contracts;
using Moderato.Results;

namespace Moderato.Modules.Platform.Application;

internal static class DeadLetterAudit
{
    public const string EntityType = "dead-letter";
    public const string ContentViewed = "audit.platform.dead-letter-content-viewed";
    public const string Replayed = "audit.platform.dead-letter-replayed";
    public const string Discarded = "audit.platform.dead-letter-discarded";

    // Who: the audit record's user. Which message: the subject. Never the content.
    public static Task RecordAsync(
        this IAuditRecorder audit,
        string key,
        AuditCategory category,
        DeadLetterRef reference,
        CancellationToken cancellationToken) =>
        audit.RecordAndSaveAsync(
            key,
            new Dictionary<string, AuditValue> { ["kind"] = reference.Kind.ToString() },
            category,
            new AuditSubject(EntityType, reference.Id),
            cancellationToken);
}

internal sealed class SearchDeadLetters(
    DeadLetterSources sources
)
{
    public async Task<PagedResult<DeadLetterListItem>> HandleAsync(
        DeadLettersQuery query,
        CancellationToken cancellationToken)
    {
        var all = await sources.ListAsync(query.Kind, cancellationToken).ConfigureAwait(false);
        var found = all
            .Where(
                i => string.IsNullOrWhiteSpace(query.Search)
                    || i.Type.Contains(query.Search, StringComparison.OrdinalIgnoreCase)
                    || i.Source.Contains(query.Search, StringComparison.OrdinalIgnoreCase))
            .OrderBy(i => i.At)
            .ToList();
        return PagedResult.Create(
            [.. found.Skip((query.Page - 1) * query.PageSize).Take(query.PageSize)],
            query,
            found.Count);
    }
}

// The view is recorded first: no record, no content.
internal sealed class ViewDeadLetterContent(
    DeadLetterSources sources,
    [FromKeyedServices(PlatformModule.ModuleName)] IAuditRecorder audit
)
{
    public async Task<Result<DeadLetterContentResponse, DeadLetterNotFoundError>> HandleAsync(
        DeadLetterRef reference,
        CancellationToken cancellationToken)
    {
        if (await sources.ContentAsync(reference, cancellationToken).ConfigureAwait(false) is not { } content)
            return new DeadLetterNotFoundError(reference.Id);

        await audit.RecordAsync(DeadLetterAudit.ContentViewed, AuditCategory.Read, reference, cancellationToken)
            .ConfigureAwait(false);
        return content;
    }
}

// Critical action: only a person, in the app (ADR-0067).
[OnlyInApp]
internal sealed class ReplayDeadLetter(
    DeadLetterSources sources,
    [FromKeyedServices(PlatformModule.ModuleName)] IAuditRecorder audit
)
{
    public async Task<Result<DeadLetterNotFoundError>> HandleAsync(
        DeadLetterRef reference,
        CancellationToken cancellationToken)
    {
        if (!await sources.ReplayAsync(reference, cancellationToken).ConfigureAwait(false))
            return new DeadLetterNotFoundError(reference.Id);

        await audit.RecordAsync(DeadLetterAudit.Replayed, AuditCategory.Change, reference, cancellationToken)
            .ConfigureAwait(false);
        return new Success();
    }
}

// Critical action: only a person, in the app (ADR-0067).
[OnlyInApp]
internal sealed class DiscardDeadLetter(
    DeadLetterSources sources,
    [FromKeyedServices(PlatformModule.ModuleName)] IAuditRecorder audit
)
{
    public async Task<Result<DeadLetterNotFoundError>> HandleAsync(
        DeadLetterRef reference,
        CancellationToken cancellationToken)
    {
        if (!await sources.DiscardAsync(reference, cancellationToken).ConfigureAwait(false))
            return new DeadLetterNotFoundError(reference.Id);

        await audit.RecordAsync(DeadLetterAudit.Discarded, AuditCategory.Change, reference, cancellationToken)
            .ConfigureAwait(false);
        return new Success();
    }
}
