using Moderato.Auditing.Primitives;

namespace Moderato.Modules.Audit.Application;

internal interface IAuditRecordStore
{
    Task<bool> ContainsAsync(AuditRecordedIntegrationEvent record, CancellationToken cancellationToken);

    Task AddAsync(AuditRecordedIntegrationEvent record, CancellationToken cancellationToken);
}
