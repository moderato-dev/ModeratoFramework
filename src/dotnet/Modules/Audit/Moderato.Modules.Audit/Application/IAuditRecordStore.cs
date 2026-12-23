using Moderato.Auditing.Primitives;

namespace Moderato.Modules.Audit.Application;

internal interface IAuditRecordStore
{
    Task<bool> ContainsAsync(Guid recordId, CancellationToken cancellationToken);

    Task AddAsync(AuditRecordedIntegrationEvent record, CancellationToken cancellationToken);
}
