using Moderato.Jobs.Abstractions;
using Moderato.Messaging.Abstractions;
using Moderato.Modules.Platform.Contracts.Responses;
using Moderato.Modules.Platform.Contracts;

namespace Moderato.Modules.Platform.Application;

// Every store and adapter of the host: an ID belongs to exactly one of them, so each is asked in turn.
internal sealed class DeadLetterSources(
    IEnumerable<IDeadLetters> messages,
    IEnumerable<IDeadJobs> jobs
)
{
    private const int FetchPerSource = 500;

    public async Task<IReadOnlyList<DeadLetterListItem>> ListAsync(
        DeadLetterKind? kind,
        CancellationToken cancellationToken)
    {
        var items = new List<DeadLetterListItem>();
        if (kind is null or DeadLetterKind.Message)
        {
            foreach (var source in messages)
            {
                items.AddRange(
                    (await source.ListAsync(FetchPerSource, cancellationToken).ConfigureAwait(false)).Select(
                        e => Item(
                            DeadLetterKind.Message,
                            e.Id,
                            e.Type,
                            e.At,
                            e.Error,
                            e.Attempts,
                            e.Source,
                            e.TenantId)));
            }
        }

        if (kind is null or DeadLetterKind.Job)
        {
            foreach (var source in jobs)
            {
                items.AddRange(
                    (await source.ListAsync(FetchPerSource, cancellationToken).ConfigureAwait(false)).Select(
                        e => Item(
                            DeadLetterKind.Job,
                            e.Id,
                            e.Type,
                            e.At,
                            e.Error,
                            e.Attempts,
                            e.Source,
                            e.TenantId)));
            }
        }

        return items;
    }

    public async Task<DeadLetterContentResponse?> ContentAsync(
        DeadLetterRef reference,
        CancellationToken cancellationToken)
    {
        if (reference.Kind == DeadLetterKind.Message)
        {
            foreach (var source in messages)
            {
                if (await source.GetContentAsync(reference.Id, cancellationToken).ConfigureAwait(false) is { } content)
                {
                    var error = (await source.ListAsync(FetchPerSource, cancellationToken).ConfigureAwait(false))
                        .FirstOrDefault(e => e.Id == reference.Id)?.Error ?? string.Empty;
                    return Response(reference, error, content.Body);
                }
            }
        }
        else
        {
            foreach (var source in jobs)
            {
                if (await source.GetContentAsync(reference.Id, cancellationToken).ConfigureAwait(false) is { } content)
                {
                    var error = (await source.ListAsync(FetchPerSource, cancellationToken).ConfigureAwait(false))
                        .FirstOrDefault(e => e.Id == reference.Id)?.Error ?? string.Empty;
                    return Response(reference, error, content.Body);
                }
            }
        }

        return null;
    }

    public async Task<bool> ReplayAsync(DeadLetterRef reference, CancellationToken cancellationToken)
    {
        if (reference.Kind == DeadLetterKind.Message)
        {
            foreach (var source in messages)
            {
                if (await source.ReplayAsync(reference.Id, cancellationToken).ConfigureAwait(false))
                    return true;
            }
        }
        else
        {
            foreach (var source in jobs)
            {
                if (await source.ReplayAsync(reference.Id, cancellationToken).ConfigureAwait(false))
                    return true;
            }
        }

        return false;
    }

    public async Task<bool> DiscardAsync(DeadLetterRef reference, CancellationToken cancellationToken)
    {
        if (reference.Kind == DeadLetterKind.Message)
        {
            foreach (var source in messages)
            {
                if (await source.DiscardAsync(reference.Id, cancellationToken).ConfigureAwait(false))
                    return true;
            }
        }
        else
        {
            foreach (var source in jobs)
            {
                if (await source.DiscardAsync(reference.Id, cancellationToken).ConfigureAwait(false))
                    return true;
            }
        }

        return false;
    }

    private static DeadLetterContentResponse Response(DeadLetterRef reference, string error, string body) => new()
    {
        Kind = reference.Kind,
        Id = reference.Id,
        Error = error,
        Body = body,
    };

    private static DeadLetterListItem Item(
        DeadLetterKind kind,
        string id,
        string type,
        DateTimeOffset at,
        string error,
        int attempts,
        string source,
        string? tenantId) => new()
        {
            Kind = kind,
            Id = id,
            Type = type,
            At = at,
            Error = ErrorSummary.Of(error),
            Attempts = attempts,
            Source = source,
            TenantId = tenantId,
        };
}
