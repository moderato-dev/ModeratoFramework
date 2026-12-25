using Moderato.Contracts;
using Moderato.Modules.MailTemplates.Domain;
using Moderato.Results;

namespace Moderato.Modules.MailTemplates.Application;

internal interface IMailTextStore
{
    // Of the platform and, when given, of the tenant; also a version that went back to the original.
    Task<IReadOnlyList<MailTextVersion>> CurrentAsync(
        Guid? tenantId,
        string mailType,
        string language,
        CancellationToken cancellationToken);

    // The changed texts of one layer.
    Task<IReadOnlyList<ChangedText>> ChangedAsync(Guid? tenantId, CancellationToken cancellationToken);

    Task<PagedResult<MailTextVersion>> VersionsAsync(
        Guid? tenantId,
        string mailType,
        string language,
        PageRequest page,
        CancellationToken cancellationToken);

    // Fails when somebody else added the same number first.
    Task<Result<ConcurrencyConflictError>> AddAsync(MailTextVersion version, CancellationToken cancellationToken);

    // Writes what is queued in the outbox of the module.
    Task SaveAsync(CancellationToken cancellationToken);
}

internal sealed record ChangedText(string MailType, string Language);
