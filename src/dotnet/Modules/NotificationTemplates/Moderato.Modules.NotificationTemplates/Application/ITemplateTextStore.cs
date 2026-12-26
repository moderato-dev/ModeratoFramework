using Moderato.Contracts;
using Moderato.Modules.NotificationTemplates.Domain;
using Moderato.Results;

namespace Moderato.Modules.NotificationTemplates.Application;

internal interface ITemplateTextStore
{
    // Of the platform and, when given, of the tenant; also a version that went back to the original.
    Task<IReadOnlyList<TemplateTextVersion>> CurrentAsync(
        Guid? tenantId,
        string typeKey,
        string channel,
        string language,
        CancellationToken cancellationToken);

    // The changed texts of one layer.
    Task<IReadOnlyList<ChangedText>> ChangedAsync(Guid? tenantId, CancellationToken cancellationToken);

    Task<PagedResult<TemplateTextVersion>> VersionsAsync(
        Guid? tenantId,
        string typeKey,
        string channel,
        string language,
        PageRequest page,
        CancellationToken cancellationToken);

    // Fails when somebody else added the same number first.
    Task<Result<ConcurrencyConflictError>> AddAsync(TemplateTextVersion version, CancellationToken cancellationToken);

    // Writes what is queued in the outbox of the module.
    Task SaveAsync(CancellationToken cancellationToken);
}

internal sealed record ChangedText(string TypeKey, string Channel, string Language);
